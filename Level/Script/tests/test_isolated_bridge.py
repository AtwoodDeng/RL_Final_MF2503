import unittest
from level_challenge.isolated_bridge import IsolatedBridge


class FakeBridge:
    instances=[]
    def __init__(self,harness,snapshot,log_dir,**kwargs):
        self.pending=None;self.closed=False;self.log_dir=log_dir
        self.bucket=kwargs['bucket'];self.calls=[];self.instances.append(self)
    def reset(self,*args,**kwargs):self.calls.append((args,kwargs));return len(self.instances)
    def close(self):self.closed=True


class IsolatedBridgeTests(unittest.TestCase):
    def setUp(self):FakeBridge.instances=[]
    def test_each_episode_gets_new_process_and_unique_logs(self):
        with IsolatedBridge(FakeBridge,'h','s','logs',bucket='train') as bridge:
            bridge.reset('first');bridge.reset('second')
            self.assertEqual(len(FakeBridge.instances),2)
            self.assertTrue(FakeBridge.instances[0].closed)
            self.assertNotEqual(FakeBridge.instances[0].log_dir,FakeBridge.instances[1].log_dir)
        self.assertTrue(FakeBridge.instances[1].closed)
    def test_replay_bucket_switch_persists_for_later_episodes(self):
        bridge=IsolatedBridge(FakeBridge,'h','s','logs',bucket='replay')
        bridge.reset('replay');bridge.bucket='train';bridge.reset('next')
        self.assertEqual([b.bucket for b in FakeBridge.instances],['train','train'])
    def test_pending_action_cannot_be_discarded(self):
        bridge=IsolatedBridge(FakeBridge,'h','s','logs',bucket='train')
        bridge.reset('first');bridge.inner.pending={'decisionId':1}
        with self.assertRaises(ValueError):bridge.reset('second')
        self.assertFalse(bridge.inner.closed)
        self.assertEqual(len(FakeBridge.instances),1)


if __name__=='__main__':unittest.main()
