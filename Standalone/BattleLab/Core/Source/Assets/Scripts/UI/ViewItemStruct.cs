
namespace Game.Hotfix
{
    public class ViewItemStruct<T, A>
    {
        public T Data1
        {
            get;
            private set;
        }
        public A Data2
        {
            get;
            private set;
        }
        public static ViewItemStruct<T, A> Create(T data1, A data2)
        {
            ViewItemStruct<T, A> data =new ViewItemStruct<T, A>();
            data.Data1 = data1;
            data.Data2 = data2;
            return data;
        }
    }
    public class ViewItemStruct<T, A, B>
    {
        public T Data1
        {
            get;
            private set;
        }
        public A Data2
        {
            get;
            private set;
        }

        public B Data3
        {
            get;
            private set;
        }

        public static ViewItemStruct<T, A, B> Create(T data1, A data2, B data3)
        {
            ViewItemStruct<T, A, B> data = new ViewItemStruct<T, A, B>();
            data.Data1 = data1;
            data.Data2 = data2;
            data.Data3 = data3;
            return data;
        }
    }
}
