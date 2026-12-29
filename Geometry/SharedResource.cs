using System;

namespace TurkishSignBuilder.Geometry
{
    /// <summary>
    /// Birden çok tabelanın paylaştığı, elle yok edilmesi gereken nesneler (doku, malzeme, mesh); Unity bunları çöp
    /// toplayıcıya bırakmaz. Oluşturan ilk kullanıcıdır; son kullanıcı bırakınca yok edilir. Bu sınıf Unity'ye bağlı
    /// değildir; sayım oyunu açmadan test edilir.
    /// </summary>
    internal abstract class SharedResource
    {
        private int m_Users = 1;

        /// <summary>Yok edilirken bir kez çağrılır; önbellek kaydını siler.</summary>
        internal Action Destroying { get; set; }

        public void Acquire()
        {
            if (m_Users == 0)
                throw new ObjectDisposedException(GetType().Name);
            m_Users++;
        }

        /// <summary>Yok edilmiş nesnede etkisizdir; temizlikten sonra gelen geç bir bırakma ikinci kez yok etmez.</summary>
        public void Release()
        {
            if (m_Users > 0 && --m_Users == 0)
                Finish();
        }

        /// <summary>Kullanıcılarına bakmadan yok eder.</summary>
        internal void ForceDestroy()
        {
            if (m_Users == 0)
                return;
            m_Users = 0;
            Finish();
        }

        private void Finish()
        {
            Destroying?.Invoke();
            Destroy();
        }

        protected abstract void Destroy();
    }
}
