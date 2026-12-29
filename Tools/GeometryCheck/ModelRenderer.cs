using System;
using System.Collections.Generic;
using TurkishSignBuilder.Geometry;
using TurkishSignBuilder.Rendering;

namespace TurkishSignBuilder.Tools
{
    /// <summary>
    /// Modeli oyunu açmadan görmek için derinlik tamponlu yazılım çizici. Unity ile aynı kabulleri kullanır: sol elli
    /// eksenler, saat yönünde ön yüz (arka yüzler çizilmez), V = 0 dokunun ilk (alt) satırı.
    /// </summary>
    internal static class ModelRenderer
    {
        private static readonly Vec3 s_Light = new Vec3(-0.45f, 0.75f, -0.6f).Normalized;

        /// <summary>Arkadan gelen zayıf ışık; arka görünüşte kiriş ve braketler levhadan ayırt edilsin.</summary>
        private static readonly Vec3 s_Fill = new Vec3(0.8f, 0.45f, 0.4f).Normalized;

        public static SignBitmap Render(SignModelData model, IReadOnlyList<SignBitmap> plates, Vec3 eye, Vec3 target, int width, int height, float fieldOfView = 50)
        {
            var bitmap = new SignBitmap(width, height);
            for (var i = 0; i < width * height; i++)
                Set(bitmap, i, i / width < height / 2 ? (165, 195, 225) : (120, 135, 110));

            var forward = (target - eye).Normalized;
            var right = Vec3.Cross(new Vec3(0, 1, 0), forward).Normalized;
            var up = Vec3.Cross(forward, right);
            var focal = (float)(height / 2 / Math.Tan(fieldOfView * Math.PI / 360));
            var depth = new float[width * height];
            var textures = new List<byte[]>();
            foreach (var plate in plates)
                textures.Add(plate.ToBottomUpRgba());

            (float X, float Y, float W) Project(Vec3 p)
            {
                var d = p - eye;
                var z = Vec3.Dot(d, forward);
                return (width / 2f + Vec3.Dot(d, right) / z * focal, height / 2f - Vec3.Dot(d, up) / z * focal, 1 / z);
            }

            var mesh = model.Mesh;
            for (var s = 0; s < mesh.Submeshes.Count; s++)
            {
                var triangles = mesh.Submeshes[s];
                for (var t = 0; t < triangles.Count; t += 3)
                {
                    int ia = triangles[t], ib = triangles[t + 1], ic = triangles[t + 2];
                    var a = Project(mesh.Positions[ia]);
                    var b = Project(mesh.Positions[ib]);
                    var c = Project(mesh.Positions[ic]);
                    if (a.W <= 0 || b.W <= 0 || c.W <= 0)
                        continue;

                    var area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                    if (area <= 0) // Ekranda Y aşağı baktığından saat yönü pozitif alandır.
                        continue;

                    int x0 = Math.Max(0, (int)Math.Min(a.X, Math.Min(b.X, c.X))), x1 = Math.Min(width - 1, (int)Math.Max(a.X, Math.Max(b.X, c.X)));
                    int y0 = Math.Max(0, (int)Math.Min(a.Y, Math.Min(b.Y, c.Y))), y1 = Math.Min(height - 1, (int)Math.Max(a.Y, Math.Max(b.Y, c.Y)));
                    for (var y = y0; y <= y1; y++)
                    {
                        for (var x = x0; x <= x1; x++)
                        {
                            float px = x + 0.5f, py = y + 0.5f;
                            var wa = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
                            var wb = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area;
                            var wc = 1 - wa - wb;
                            if (wa < 0 || wb < 0 || wc < 0)
                                continue;

                            var w = wa * a.W + wb * b.W + wc * c.W;
                            if (w <= depth[y * width + x])
                                continue;

                            depth[y * width + x] = w;
                            wa *= a.W / w;
                            wb *= b.W / w;
                            wc *= c.W / w;
                            var normal = mesh.Normals[ia] * wa + mesh.Normals[ib] * wb + mesh.Normals[ic] * wc;
                            var light = 0.45f + 0.55f * Math.Max(0, Vec3.Dot(normal, s_Light)) + 0.45f * Math.Max(0, Vec3.Dot(normal, s_Fill));
                            (int R, int G, int B) color = s == SignModelData.ConcreteSubmesh ? (150, 148, 142) : (176, 180, 184);
                            if (s >= SignModelData.FirstPlateSubmesh)
                            {
                                var plate = s - SignModelData.FirstPlateSubmesh;
                                var u = mesh.Uvs[ia].U * wa + mesh.Uvs[ib].U * wb + mesh.Uvs[ic].U * wc;
                                var v = mesh.Uvs[ia].V * wa + mesh.Uvs[ib].V * wb + mesh.Uvs[ic].V * wc;
                                color = Sample(textures[plate], plates[plate].Width, plates[plate].Height, u, v);
                            }

                            Set(bitmap, y * width + x, ((int)Math.Min(color.R * light, 255), (int)Math.Min(color.G * light, 255), (int)Math.Min(color.B * light, 255)));
                        }
                    }
                }
            }

            return bitmap;
        }

        /// <summary>Unity'nin doku adreslemesi: V yukarı doğru artar ve ilk bayt sol alt pikseldir.</summary>
        public static (int R, int G, int B) Sample(byte[] bottomUp, int width, int height, float u, float v)
        {
            int x = Math.Min(Math.Max((int)(u * width), 0), width - 1), y = Math.Min(Math.Max((int)(v * height), 0), height - 1);
            var i = (y * width + x) * 4;
            return (bottomUp[i], bottomUp[i + 1], bottomUp[i + 2]);
        }

        private static void Set(SignBitmap bitmap, int pixel, (int R, int G, int B) color)
        {
            bitmap.Rgba[pixel * 4] = (byte)color.R;
            bitmap.Rgba[pixel * 4 + 1] = (byte)color.G;
            bitmap.Rgba[pixel * 4 + 2] = (byte)color.B;
            bitmap.Rgba[pixel * 4 + 3] = 255;
        }
    }
}
