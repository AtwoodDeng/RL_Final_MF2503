namespace GameFramework.Data
{
    public interface IData
    {
        string Name { get; }

        void Init();

        void PreLoad(bool isConfig);
        void Load(bool isConfig);

        void Unload();

        void Shutdown();
    }
}

