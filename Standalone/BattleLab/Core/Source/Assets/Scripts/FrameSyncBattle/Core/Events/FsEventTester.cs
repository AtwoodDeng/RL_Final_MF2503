using UnityEngine;

namespace FrameSyncBattle
{
    
    public class FsEvt1 : IFsGameEvent
    {
        public string Param;
    }
    public class FsEvt2 : IFsGameEvent
    {
        public string Param1;
        public string Param2;
    }
    public class FsEventTester : MonoBehaviour
    {
        public FsGameEventHandler Handler = new FsGameEventHandler();

        [ContextMenu("Te")]
        public void Test()
        {
            Handler.Regist<FsEvt1>((Evt1));
            Handler.Raise(new FsEvt1(){Param = "AA"});
            Handler.Regist<FsEvt2>((Evt2));
            Handler.Raise(new FsEvt2(){Param1 = "P1",Param2 = "P2"});
        }
        private void Evt1(FsEvt1 evt)
        {
            Debug.Log(evt.Param);
        }
        private void Evt2(FsEvt2 evt)
        {
            Debug.Log(evt.Param1 + "," + evt.Param2);
        }
    }
}