using System;
using System.Collections.Generic;
using System.IO;

namespace TurkishSignBuilder.Rendering
{
    /// <summary>
    /// DLL içine gömülü font ve piktogramlar. Oyun modu Assembly.Load(byte[]) ile yüklediği için Assembly.Location
    /// boştur; bu yüzden diskten okuma yerine gömülü kaynak kullanılır.
    /// </summary>
    internal static class SignResources
    {
        private static readonly Dictionary<SignFont, TrueTypeFont> s_Fonts = new Dictionary<SignFont, TrueTypeFont>();
        private static readonly Dictionary<string, Pictogram> s_Icons = new Dictionary<string, Pictogram>();

        /// <summary>Metinde [ad] biçiminde yazılan piktogramlar. Anahtarlar Türkçe harfleri sadeleştirilmiş halde tutulur.</summary>
        private static readonly Dictionary<string, string> s_IconFiles = new Dictionary<string, string>
        {
            ["havalimani"] = "Turkey_road_sign_B-6a.svg",
            ["otogar"] = "Turkey_road_sign_(coach_station_figure).svg",
            ["gar"] = "Turkey_road_sign_(station_figure).svg",
            ["kopru"] = "Turkey_road_sign_(drawbridge_figure).svg",
            ["feribot"] = "Turkey_road_sign_(ferryboat_figure).svg",
            ["sanayi"] = "Turkey_road_sign_(industrial_area_figure).svg",
            ["kayak"] = "Turkey_road_sign_(skiing_figure).svg",
            ["plaj"] = "Turkey_road_sign_(swimming_figure).svg",
            ["hastane"] = "Turkey_road_sign_B-15.svg",
            ["otoyol"] = "Turkey_road_sign_B-18_(2).svg",
            ["durak"] = "Turkey_road_sign_B-22.svg",
            ["yakit"] = "Turkey_road_sign_B-26.svg",
            ["lokanta"] = "Turkey_road_sign_B-28.svg",
            ["tunel"] = "Turkey_road_sign_B-49.svg",
            ["tren"] = "Turkey_road_sign_B-58a.svg",
            ["otobus"] = "Turkey_road_sign_B-58b.svg",
            ["tramvay"] = "Turkey_road_sign_B-59.svg",
        };

        /// <summary>İngilizce karşılıklar. Aynı piktogramın yalnızca ikinci adıdır; arayüz dilinden bağımsız olarak hep geçerlidir.</summary>
        private static readonly Dictionary<string, string> s_EnglishNames = new Dictionary<string, string>
        {
            ["airport"] = "havalimani",
            ["bus_station"] = "otogar",
            ["coach"] = "otogar",
            ["train_station"] = "gar",
            ["bridge"] = "kopru",
            ["ferry"] = "feribot",
            ["industry"] = "sanayi",
            ["ski"] = "kayak",
            ["beach"] = "plaj",
            ["hospital"] = "hastane",
            ["motorway"] = "otoyol",
            ["highway"] = "otoyol",
            ["stop"] = "durak",
            ["fuel"] = "yakit",
            ["gas"] = "yakit",
            ["food"] = "lokanta",
            ["restaurant"] = "lokanta",
            ["tunnel"] = "tunel",
            ["train"] = "tren",
            ["bus"] = "otobus",
            ["tram"] = "tramvay",
        };

        private static readonly HashSet<string> s_BlackFigures = new HashSet<string>
        {
            "durak", "yakit", "lokanta", "tunel", "tren", "otobus", "tramvay",
        };

        public static TrueTypeFont GetFont(SignFont font)
        {
            if (!s_Fonts.TryGetValue(font, out var result))
            {
                using (var stream = Open(font == SignFont.Bold ? "overpass-bold.ttf" : "overpass-semibold.ttf"))
                using (var memory = new MemoryStream())
                {
                    stream.CopyTo(memory);
                    s_Fonts[font] = result = new TrueTypeFont(memory.ToArray());
                }
            }

            return result;
        }

        /// <summary>Tanınmayan ad için null döner.</summary>
        public static Pictogram FindIcon(string name)
        {
            var key = FoldTurkish(name.Trim());
            if (s_EnglishNames.TryGetValue(key, out var turkish))
                key = turkish;
            if (!s_IconFiles.TryGetValue(key, out var file))
                return null;

            if (!s_Icons.TryGetValue(key, out var icon))
            {
                // B-6a tam bir yön levhasıdır; portal referansındaki gibi yalnızca uçak figürü, yukarı dönük ve yazı renginde kullanılır.
                var plane = key == "havalimani";
                using (var stream = Open(file))
                    s_Icons[key] = icon = new Pictogram(new SvgImage(stream, plane ? "rect48890" : null, plane ? "rotate(-90)" : null), plane, s_BlackFigures.Contains(key));
            }

            return icon;
        }

        private static Stream Open(string name)
        {
            return typeof(SignResources).Assembly.GetManifestResourceStream(name)
                ?? throw new FileNotFoundException($"Embedded resource \"{name}\" is missing");
        }

        private static string FoldTurkish(string text)
        {
            var chars = text.ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                switch (chars[i])
                {
                    case 'ı': case 'İ': case 'I': chars[i] = 'i'; break;
                    case 'ş': case 'Ş': chars[i] = 's'; break;
                    case 'ğ': case 'Ğ': chars[i] = 'g'; break;
                    case 'ü': case 'Ü': chars[i] = 'u'; break;
                    case 'ö': case 'Ö': chars[i] = 'o'; break;
                    case 'ç': case 'Ç': chars[i] = 'c'; break;
                    default: chars[i] = char.ToLowerInvariant(chars[i]); break;
                }
            }

            return new string(chars);
        }
    }

    internal sealed class Pictogram
    {
        public SvgImage Image { get; }

        /// <summary>Kendi renkleri yerine yazı rengiyle boyanan, zeminsiz figür.</summary>
        public bool IsFigure { get; }

        /// <summary>Beyaz alan üzerinde siyah figür içeren hizmet levhası (B-22, B-26 ...); diğerlerinde figür beyazdır.</summary>
        private readonly bool m_HasBlackFigure;

        public Pictogram(SvgImage image, bool isFigure, bool hasBlackFigure)
        {
            Image = image;
            IsFigure = isFigure;
            m_HasBlackFigure = hasBlackFigure;
        }

        /// <summary>(x, y) sol üst köşedir; en-boy oranı korunur.</summary>
        public void Draw(SignScene scene, double x, double y, double width, SignColor foreground, SignColor? monochromeGround = null)
        {
            var bounds = Image.Bounds;
            var k = width / bounds.Width;
            var matrix = new Matrix2D(k, 0, 0, k, x - bounds.MinX * k, y - bounds.MinY * k);
            foreach (var shape in Image.Shapes)
                scene.Add(shape.Path, matrix, GetColor(shape.Color, foreground, monochromeGround));
        }

        private SignColor GetColor(SignColor original, SignColor foreground, SignColor? monochromeGround)
        {
            if (IsFigure)
                return foreground;
            if (monochromeGround == null || original.Equals(SignColor.Black))
                return monochromeGround == null ? original : foreground;

            // Figürün siyah kalması için beyaz figürlü plakalar ters çevrilir, siyah figürlülerde yalnızca renkli zemin siyahlaşır.
            var isWhite = original.Equals(SignColor.White);
            return isWhite == m_HasBlackFigure ? monochromeGround.Value : foreground;
        }
    }
}
