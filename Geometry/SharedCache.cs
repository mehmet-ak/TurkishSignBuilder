using System;
using System.Collections.Generic;
using System.Linq;

namespace TurkishSignBuilder.Geometry
{
    /// <summary>
    /// İçeriğine göre aranan ortak kaynaklar. Yalnızca kullanımdaki kaynakları tutar: son kullanıcı bırakınca kaynak yok
    /// edilir ve kaydı silinir, önbellek kendi başına bellek tutmaz.
    /// </summary>
    internal sealed class SharedCache<TKey, TResource> where TResource : SharedResource
    {
        private readonly Dictionary<TKey, TResource> m_Items = new Dictionary<TKey, TResource>();

        /// <summary>Şu anda bellekte olan kaynak sayısı.</summary>
        public int Count => m_Items.Count;

        /// <summary>Kullanım hakkı çağırana geçer; işi bitince Release çağırmalıdır.</summary>
        /// <param name="key">Sonradan değişmemelidir.</param>
        /// <param name="create">Yalnızca kaynak bellekte yoksa çağrılır; hata verirse önbelleğe hiçbir şey eklenmez.</param>
        public TResource Acquire(TKey key, Func<TResource> create)
        {
            if (m_Items.TryGetValue(key, out var item))
            {
                item.Acquire();
                return item;
            }

            item = create();
            m_Items.Add(key, item);
            item.Destroying = () => m_Items.Remove(key);
            return item;
        }

        /// <summary>Güvenlik ağı: hâlâ duran kaynakları yok eder ve sayısını döndürür. Doğru çalışan kodda 0'dır.</summary>
        public int DestroyAll()
        {
            var left = m_Items.Values.ToList();
            left.ForEach(item => item.ForceDestroy());
            return left.Count;
        }
    }
}
