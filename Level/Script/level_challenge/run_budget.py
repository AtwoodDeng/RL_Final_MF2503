"""Persistent, fail-closed campaign limits, charged before simulation starts.

Reservations are never refunded: crashes and failed starts consume the allowance.
Only callers wired to this ledger are covered; this is not a global process limit.
"""
import json
import sqlite3


class BudgetExceeded(RuntimeError):
    pass


class RunBudget:
    def __init__(self, path, limits):
        if not limits or any(type(v) is not int or v < 0 for v in limits.values()):
            raise ValueError('Explicit nonnegative integer limits required')
        if 'total' not in limits:
            raise ValueError('Total limit required')
        self.path = str(path)
        self.limits = dict(limits)
        with self._connect() as db:
            db.execute('CREATE TABLE IF NOT EXISTS settings (id INTEGER PRIMARY KEY CHECK(id=1), value TEXT)')
            db.execute('CREATE TABLE IF NOT EXISTS starts (id INTEGER PRIMARY KEY, bucket TEXT, detail TEXT, at TEXT DEFAULT CURRENT_TIMESTAMP)')
            encoded = json.dumps(limits, sort_keys=True)
            db.execute('INSERT OR IGNORE INTO settings VALUES (1, ?)', (encoded,))
            if db.execute('SELECT value FROM settings WHERE id=1').fetchone()[0] != encoded:
                raise ValueError('Existing campaign limits cannot change')

    def _connect(self):
        return sqlite3.connect(self.path, timeout=30)

    def reserve(self, bucket, detail):
        if bucket == 'total' or bucket not in self.limits:
            raise ValueError('Unknown budget bucket')
        with self._connect() as db:
            db.execute('BEGIN IMMEDIATE')
            total = db.execute('SELECT COUNT(*) FROM starts').fetchone()[0]
            count = db.execute('SELECT COUNT(*) FROM starts WHERE bucket=?', (bucket,)).fetchone()[0]
            if total >= self.limits['total'] or count >= self.limits[bucket]:
                raise BudgetExceeded(f'Simulation limit reached: {bucket}={count}, total={total}')
            return db.execute('INSERT INTO starts(bucket,detail) VALUES (?,?)',
                              (bucket, json.dumps(detail, ensure_ascii=False))).lastrowid

    def counts(self):
        with self._connect() as db:
            counts = {k:0 for k in self.limits}
            counts.update(dict(db.execute('SELECT bucket,COUNT(*) FROM starts GROUP BY bucket')))
            counts['total'] = sum(v for k,v in counts.items() if k != 'total')
            return counts
