import json
import os
import queue
import subprocess
import threading
import time
from pathlib import Path
from .config import REPO, artifact_path, validate_config, runtime_hash

class ProtocolError(RuntimeError):
    pass

class BattleBridge:
    def __init__(self, harness, snapshot, log_dir, timeout=60, snapshot_schema=2, record_transport=None):
        if snapshot_schema not in (1,2,3,4): raise ValueError("Unsupported snapshot schema")
        self.snapshot_schema = snapshot_schema
        self.runtime_fingerprint = runtime_hash(harness)
        self.timeout = timeout
        self.pending = None
        self.episode = None
        self.sequence = 0
        self.applied = []
        self.inbox = queue.Queue()
        self.lock = threading.Lock()
        log_dir = artifact_path(log_dir)
        log_dir.mkdir(parents=True, exist_ok=True)
        # transport.ndjson is a byte-for-byte mirror of the C# protocol.ndjson (plus a
        # monotonic timestamp wrapper) and no script reads it: it was ~48% of every run's
        # artifact bytes. Off by default; set P10_LEVEL_TRANSPORT_LOG=1 (or pass
        # record_transport=True) only when debugging the wire protocol itself.
        if record_transport is None:
            record_transport = os.environ.get("P10_LEVEL_TRANSPORT_LOG", "").strip().lower() in ("1", "true", "yes")
        self.events = (log_dir / "transport.ndjson").open("x", encoding="utf-8") if record_transport else None
        # Direct binary file preserves original stderr bytes and cannot fill a pipe while waiting.
        self.stderr = (log_dir / "stderr.log").open("xb")
        self.command = ["dotnet", str(harness), "--rl-stdio", "--repo-root", str(REPO), "--datatable-dir", str(snapshot)]
        self.process = subprocess.Popen(self.command, cwd=REPO, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                                        stderr=self.stderr, text=True, encoding="utf-8", bufsize=1,
                                        creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        self.readers = [threading.Thread(target=self._read_stdout, daemon=True)]
        for reader in self.readers:
            reader.start()
        try:
            self.hello = self.receive()
            if self.hello["type"] != "hello" or self.hello["data"]["task"] != "level_challenge":
                raise ProtocolError("Wrong handshake/task")
            if snapshot_schema == 4 and (4 not in self.hello['data'].get('supportedSnapshotSchemas',[]) or
                                         self.hello['data'].get('publicV4') != 'public_minimal_events_v4'):
                raise ProtocolError('Harness does not support public V4')
            if snapshot_schema == 3 and (3 not in self.hello['data'].get('supportedSnapshotSchemas',[]) or
                                        self.hello['data'].get('publicV3') != 'public_events_v3'):
                raise ProtocolError('Harness does not support public V3')
            if snapshot_schema == 2 and (2 not in self.hello["data"].get("supportedSnapshotSchemas", []) or
                                        self.hello["data"].get("visibilityVersion") != "public_events_v2" or
                                        self.hello["data"].get("effectSchemaVersion") != "typed_effects_v2" or
                                        "candidate_index_events_v2" not in self.hello["data"].get("actionVersions", [])):
                raise ProtocolError("Harness does not support requested public v2 contract")
        except BaseException:
            self.close()
            raise

    def _record(self, direction, raw):
        if self.events is None:
            return
        with self.lock:
            self.events.write(json.dumps({"monotonic": time.monotonic(), "direction": direction, "raw": raw}, ensure_ascii=False) + "\n")
            self.events.flush()

    def record_routing(self, record):
        self._record('routing',json.dumps(record,ensure_ascii=False,allow_nan=False))

    def _read_stdout(self):
        try:
            for line in self.process.stdout:
                self._record("receive", line.rstrip("\n"))
                self.inbox.put(line)
        except (UnicodeError, OSError) as exc:
            self.inbox.put(exc)
        finally:
            self.inbox.put(None)

    def send(self, message):
        message = {"protocolVersion": 1, **message}
        raw = json.dumps(message, ensure_ascii=False, allow_nan=False)
        self._record("send", raw)
        try:
            self.process.stdin.write(raw + "\n")
            self.process.stdin.flush()
        except (BrokenPipeError, OSError) as exc:
            raise ProtocolError("Harness exited while sending") from exc

    def receive(self):
        try:
            raw = self.inbox.get(timeout=self.timeout)
        except queue.Empty as exc:
            self.process.kill()
            raise ProtocolError("Harness response timeout") from exc
        if raw is None:
            raise ProtocolError("Harness EOF")
        if isinstance(raw, Exception):
            raise ProtocolError(f"Cannot read protocol stdout: {raw}") from raw
        try:
            message = json.loads(raw)
        except ValueError as exc:
            raise ProtocolError("Non-JSON stdout") from exc
        if message.get("protocolVersion") != 1:
            raise ProtocolError("Protocol mismatch")
        if message.get("type") == "error":
            raise ProtocolError(str(message["data"]))
        return message

    def _next(self, expected_applied=None):
        seen = False
        while True:
            message = self.receive()
            if message.get("episodeId") != self.episode:
                raise ProtocolError("Cross-episode response")
            kind = message["type"]
            if kind == "applied":
                if seen or expected_applied is None or message["decisionId"] != expected_applied:
                    raise ProtocolError("Unexpected/duplicate applied")
                if not message["data"]["accepted"]:
                    raise ProtocolError("Core did not accept action")
                seen = True
                self.applied.append(message)
                continue
            if kind not in ("decision", "terminal") or (expected_applied is not None and not seen):
                raise ProtocolError("Missing application boundary or unknown message")
            if kind == "decision":
                if message["data"].get("schemaVersion") != getattr(self, "snapshot_schema", 1):
                    raise ProtocolError("Unexpected observation schema")
                self.sequence += 1
                if message["decisionId"] != self.sequence or message["snapshotVersion"] != self.sequence:
                    raise ProtocolError("Non-monotonic snapshot")
                candidates, mask = message["data"]["candidates"], message["data"]["mask"]
                if len(candidates) != len(mask) or not any(mask):
                    raise ProtocolError("Invalid candidate mask")
                for index, candidate in enumerate(candidates):
                    if candidate["candidateIndex"] != index or candidate["selectable"] != mask[index]:
                        raise ProtocolError("Candidate/mask misalignment")
                self.pending = message
            else:
                self.pending = None
            return message

    def reset(self, config, out_dir, episode_id, action_timeout=10, artifacts="full"):
        """artifacts="full" writes protocol/decisions/damage ndjson; "summary" keeps summary.json only.

        Evaluation sweeps run thousands of episodes that no verifier reads, so callers opt them into
        "summary". Older harnesses ignore the extra field and keep writing full artifacts.
        """
        if self.pending is not None:
            raise ProtocolError("Cannot reset while awaiting action")
        if artifacts not in ("full", "summary"):
            raise ValueError("artifacts must be 'full' or 'summary'")
        validate_config(config)
        self.episode, self.sequence = episode_id, 0
        self.applied = []
        self.send({"type": "reset", "episodeId": episode_id, "config": config,
                   "snapshotSchema": self.snapshot_schema, "artifacts": artifacts,
                   "outDir": str(artifact_path(out_dir)), "actionTimeoutSeconds": action_timeout})
        return self._next()

    def step(self, index):
        if self.pending is None:
            raise ProtocolError("No pending decision")
        current = self.pending
        if isinstance(index, bool) or not isinstance(index, int) or not 0 <= index < len(current["data"]["mask"]) or not current["data"]["mask"][index]:
            raise ProtocolError("Illegal candidate index")
        self.send({"type": "action", "episodeId": self.episode, "decisionId": current["decisionId"],
                   "snapshotVersion": current["snapshotVersion"], "candidateIndex": index})
        self.pending = None
        return self._next(current["decisionId"])

    def close(self):
        if self.process.poll() is None:
            if self.pending is None:
                try:
                    self.send({"type": "close"})
                    self.process.wait(timeout=2)
                except (ProtocolError, subprocess.TimeoutExpired):
                    self.process.kill()
            else:
                self.process.kill()
        self.process.wait(timeout=5)
        for reader in self.readers:
            reader.join(timeout=5)
        for stream in (self.process.stdin, self.process.stdout, self.events, self.stderr):
            if stream is None:
                continue  # transport logging disabled
            try:
                stream.close()
            except OSError:
                pass  # A broken stdin during cleanup must not hide the original failure.

    def __enter__(self):
        return self
    def __exit__(self, *_):
        self.close()
