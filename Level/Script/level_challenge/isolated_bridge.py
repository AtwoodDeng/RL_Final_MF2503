"""One Core process per episode, avoiding process-local state between battles."""
from pathlib import Path


class IsolatedBridge:
    def __init__(self, bridge_type, harness, snapshot, log_dir, **kwargs):
        self.bridge_type=bridge_type;self.harness=harness;self.snapshot=snapshot
        self.log_dir=Path(log_dir);self.kwargs=kwargs;self.serial=0;self.used=False
        self.inner=self._open()

    def _open(self):
        return self.bridge_type(self.harness,self.snapshot,self.log_dir/f'process_{self.serial:05d}',**self.kwargs)

    def reset(self,*args,**kwargs):
        if self.used:
            if self.inner.pending is not None:raise ValueError('Cannot discard a pending episode')
            self.inner.close();self.serial+=1;self.inner=self._open()
        self.used=True
        return self.inner.reset(*args,**kwargs)

    @property
    def bucket(self):return self.kwargs['bucket']

    @bucket.setter
    def bucket(self,value):
        self.kwargs['bucket']=value;self.inner.bucket=value

    def __getattr__(self,name):return getattr(self.inner,name)
    def close(self):self.inner.close()
    def __enter__(self):return self
    def __exit__(self,*args):self.close()
