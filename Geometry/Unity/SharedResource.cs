namespace TurkishSignBuilder.Geometry.Unity
{
    /// <summary>
    /// Birden çok tabelanın paylaştığı Unity nesneleri. Oluşturan ilk kullanıcıdır; son kullanıcı bırakınca yok edilir.
    /// Unity dokuları ve mesh'leri çöp toplayıcıya bırakılamaz.
    /// </summary>
    internal abstract class SharedResource
    {
        private int m_Users = 1;

        public void Acquire() => m_Users++;

        public void Release()
        {
            if (--m_Users == 0)
                Destroy();
        }

        protected abstract void Destroy();
    }
}
