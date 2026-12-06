using UnityEngine;

namespace FrameSyncBattle
{

    public class FsGameBlockCallbackResult
    {
        public bool stopBlock = false;
        public int rtnData;

        public static FsGameBlockCallbackResult Create(int rtnData = 0, bool stopBlock = false)
        {
            FsGameBlockCallbackResult result = new FsGameBlockCallbackResult();
            result.rtnData = rtnData;
            result.stopBlock = stopBlock;
            return result;
        }

        public static FsGameBlockCallbackResult StopBlock(int rtnData = 0)
        {
            return Create(rtnData, true);
        }

        public static FsGameBlockCallbackResult NoResult()
        {
            return Create(0, false);
        }

        public int GetBlockReturnValue(){
            if ( stopBlock )
                return Mathf.Max(1,rtnData);
            else
                return 0;
        }
    }
    public interface IFsBattleGameBlock
    {
        public int CheckBlock(FsBattleLogic battle,float deltaTime);

        public void BlockCallBack(FsGameBlockCallbackResult callback );
    }
    
}