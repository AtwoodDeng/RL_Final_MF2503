"""Independent S19 win probability model using the minimal-events front end."""
from pathlib import Path

import torch
from torch import nn

from .config import file_hash, read_json
from .contracts import encoder_for
from .networks_minimal_events import MinimalEventsNetwork
from .schema_minimal_events import VERSION, create_schema
from .value_data import public_snapshot

CHECKPOINT_VERSION = 's19_value_v1'


def build_encoder(arm, schema_path=None, representation=None):
    if arm not in ('v4', 'v9-fix', 'v9-R', 'v9-RH', 'v9-RHC'):
        raise ValueError(f'Unknown value observation arm: {arm}')
    schema = read_json(schema_path) if schema_path else create_schema(
        representation or 'minimal_events_embedding')
    if representation and schema['representation'] != representation:
        raise ValueError('Representation does not match supplied schema')
    config = dict(obsVersion=VERSION, representation=schema['representation'],
                  stateInput=dict(enabled=arm != 'v4', tier=arm if arm != 'v4' else 't0t1'))
    encoder, _, contract = encoder_for(config, schema)
    return encoder, config, schema, contract


class ValueNetwork(nn.Module):
    def __init__(self, space, representation, hidden=128, *, share_encoder=False, policy_network=None):
        super().__init__()
        blocks = space.spaces
        backbone = MinimalEventsNetwork(blocks, representation, hidden=hidden,
                                        reference='skill_reference' in blocks,
                                        state=any(key in blocks for key in ('state_extra', 'progress_extra')))
        if share_encoder:
            if not isinstance(policy_network, MinimalEventsNetwork):
                raise ValueError('Sharing requires a compatible MinimalEventsNetwork')
            for name in ('hero', 'team', 'effect', 'card', 'context', 'reference', 'state_branch',
                         'progress_branch'):
                local = getattr(backbone, name, None)
                remote = getattr(policy_network, name, None)
                if local is None and remote is None:
                    continue
                if local is None or remote is None or {
                    key: value.shape for key, value in local.state_dict().items()
                } != {key: value.shape for key, value in remote.state_dict().items()}:
                    raise ValueError(f'Incompatible shared encoder block: {name}')
                setattr(backbone, name, remote)
        # Keep the original pooling and residual behavior. The PPO value head is
        # never used or shared. The policy output is discarded.
        backbone.value = nn.Sequential(nn.Linear(2 * hidden, 128), nn.Tanh(), nn.Linear(128, 1))
        self.backbone = backbone
        self.space = space
        self.share_encoder = share_encoder

    def forward(self, obs):
        return self.backbone(obs)[1].squeeze(-1)

    @torch.inference_mode()
    def predict_value(self, obs):
        if set(obs) != set(self.space.spaces):
            raise ValueError('Observation keys do not match value model contract')
        device = next(self.parameters()).device
        batch = {}
        for key, space in self.space.spaces.items():
            tensor = torch.as_tensor(obs[key], device=device)
            if tensor.shape != space.shape:
                raise ValueError(f'Observation shape mismatch: {key}')
            batch[key] = tensor.unsqueeze(0)
        return float(self(batch).sigmoid().item())


class FrozenValue:
    """One loaded artifact for encoded inference or public reward snapshots."""
    def __init__(self, path):
        path = Path(path)
        self.checkpoint = torch.load(path, map_location='cpu', weights_only=True)
        if self.checkpoint.get('version') != CHECKPOINT_VERSION:
            raise ValueError('Unsupported S19 value checkpoint')
        self.fingerprint = file_hash(path)
        checkpoint = self.checkpoint
        self.encoder, _, contract = encoder_for(checkpoint['encoderConfig'], checkpoint['schema'])
        if contract != checkpoint['contract']:
            raise ValueError('Value observation contract mismatch')
        self.model = ValueNetwork(self.encoder.space, self.encoder.representation,
                                  hidden=checkpoint['hidden'])
        self.model.load_state_dict(checkpoint['weights'])
        self.model.eval().requires_grad_(False)

    def predict_value(self, obs):
        return self.model.predict_value(obs)

    def __call__(self, public_snapshot_data):
        return self.predict_value(self.encoder.encode(public_snapshot(public_snapshot_data)))

    def reward_tracker(self, alpha):
        from .reward_progress import ProgressReward

        return ProgressReward(dict(mode='r4_value', alpha=alpha,
                                   valueCheckpointFingerprint=self.fingerprint,
                                   valueSplit=self.checkpoint['splitTeams']), value_fn=self)
