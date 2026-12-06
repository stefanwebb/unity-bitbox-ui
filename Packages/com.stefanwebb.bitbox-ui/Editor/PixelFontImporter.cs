using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.TextCore;
using UnityEngine.TextCore.LowLevel;

namespace BitboxUI.Editor
{
    /// <summary>
    /// Bakes pixel-font TTFs into TextMeshPro bitmap font assets that render crisply:
    /// - sampled at the font's native size, where one font pixel == one atlas texel
    /// - hinted raster (no SDF), so glyph edges are hard
    /// - point-filtered, mip-less atlas
    /// - static atlas with whole-pixel face metrics so glyphs always land on whole pixels
    ///
    /// To bake a font, select a .ttf/.otf in the Project window and press Bake in the "Bitbox UI Pixel
    /// Font" section at the top of its Inspector (see <see cref="PixelFontBaker"/>), or use
    /// Assets/Create/Bitbox UI/Pixel Font Asset. Baking the bundled m5x7.ttf (the default font) uses
    /// <see cref="BuildDefault"/>, with hand-tuned metrics, instead of <see cref="BuildAuto"/>.
    /// </summary>
    public static class PixelFontImporter
    {
        // Looked up by GUID (from the .meta files) so they're found whether the package sits under
        // Packages/ or Assets/.
        const string SourceFontGuid = "c96f71531c36f42fba5e6c798fee126a";   // Fonts/m5x7.ttf
        const string FontAssetGuid = "290e2d1d5beca42c1b5fa9652f5d8bb5";    // Fonts/m5x7 Pixel.asset

        /// <summary>Project path of the bundled m5x7 TTF, or empty if it's missing.</summary>
        public static string SourceFontPath => AssetDatabase.GUIDToAssetPath(SourceFontGuid);

        /// <summary>
        /// Project path of the default m5x7 TMP font asset: found by GUID, else where a rebuild puts it
        /// (next to the TTF).
        /// </summary>
        public static string FontAssetPath
        {
            get
            {
                string path = AssetDatabase.GUIDToAssetPath(FontAssetGuid);
                if (!string.IsNullOrEmpty(path)) return path;
                string src = SourceFontPath;
                return string.IsNullOrEmpty(src) ? "" : System.IO.Path.ChangeExtension(src, null) + " Pixel.asset";
            }
        }

        /// <summary>The default pixel font that new Pixel Canvases use.</summary>
        public static TMP_FontAsset DefaultFont => AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);

        /// <summary>m5x7's native size: one font pixel per unit at 16pt.</summary>
        public const int NativePointSize = 16;

        /// <summary>True for the bundled m5x7.ttf, which <see cref="BuildDefault"/> bakes with hand-tuned metrics.</summary>
        public static bool IsDefaultFont(Font font) =>
            font && AssetDatabase.GetAssetPath(font) == SourceFontPath;

        /// <summary>
        /// Rebuild the default font asset (m5x7 Pixel) in place with its hand-tuned metrics. For package
        /// maintainers: an installed package is read-only, so this only works on an embedded or local copy.
        /// </summary>
        public static void Rebuild() => BuildDefault();

        /// <summary>
        /// Bake the bundled m5x7.ttf with hand-tuned metrics (a 12px line) to <paramref name="assetPath"/>
        /// (default: the package's m5x7 Pixel.asset, rebuilt in place so references survive).
        /// </summary>
        public static TMP_FontAsset BuildDefault(string assetPath = null)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(SourceFontPath);
            if (font == null)
            {
                Debug.LogError("[Bitbox UI] Bundled m5x7.ttf not found; reinstall the Bitbox UI package.");
                return null;
            }

            // Installed packages (registry, git, Asset Store UPM) are read-only; only an embedded or local
            // package can have its font asset rebuilt in place.
            string target = string.IsNullOrEmpty(assetPath) ? FontAssetPath : assetPath;
            if (IsReadOnly(target))
            {
                Debug.LogError($"[Bitbox UI] {target} is in a read-only package; it can't be rebuilt there.");
                return null;
            }

            // Hand-tuned for m5x7: native metrics are asc 10.66 / desc -2 / line 14.09; this gives a
            // clean 12px line (cap 7 + 2 for accents above, descenders 2 + 1 gap below).
            return Build(font, target, NativePointSize, fi =>
            {
                fi.ascentLine = 9f;
                fi.descentLine = -3f;
                fi.lineHeight = 12f;
                fi.capLine = 7f;
                fi.meanLine = 5f;
                fi.underlineOffset = -2f;
                fi.underlineThickness = 1f;
                fi.strikethroughOffset = 3f;
                fi.strikethroughThickness = 1f;
                fi.superscriptOffset = 4f;
                fi.subscriptOffset = -2f;
                fi.tabWidth = 4f * 6f;
                return fi;
            });
        }

        [MenuItem("Assets/Create/Bitbox UI/Pixel Font Asset", false, 2000)]
        static void CreateFromSelection()
        {
            var fonts = new System.Collections.Generic.List<Font>();
            foreach (var obj in Selection.objects)
                if (obj is Font font) fonts.Add(font);
            PixelFontBaker.Bake(fonts);
        }

        [MenuItem("Assets/Create/Bitbox UI/Pixel Font Asset", true)]
        static bool CreateFromSelectionValidate()
        {
            foreach (var obj in Selection.objects) if (obj is Font) return true;
            return false;
        }

        /// <summary>Where <see cref="BuildAuto"/> puts a font's asset by default: "&lt;name&gt; Pixel.asset" next to it.</summary>
        public static string DefaultBakePath(Font font)
        {
            string src = AssetDatabase.GetAssetPath(font);
            return string.IsNullOrEmpty(src) ? "" : System.IO.Path.ChangeExtension(src, null) + " Pixel.asset";
        }

        /// <summary>
        /// True when <paramref name="assetPath"/> is inside a package that can't be written to (installed
        /// from a registry, git or the Asset Store). Assets/ and embedded or local packages are writable.
        /// </summary>
        public static bool IsReadOnly(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || !assetPath.StartsWith("Packages/")) return false;
            var pkg = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(assetPath);
            return pkg != null && pkg.source != UnityEditor.PackageManager.PackageSource.Embedded &&
                   pkg.source != UnityEditor.PackageManager.PackageSource.Local;
        }

        /// <summary>
        /// Detect the font's pixel grid and build a crisp bitmap TMP font asset at
        /// <paramref name="assetPath"/> (default: "&lt;name&gt; Pixel.asset" next to the font). An existing
        /// asset there is rebuilt in place, so references to it survive.
        /// </summary>
        public static TMP_FontAsset BuildAuto(Font font, string assetPath = null)
        {
            string dst = string.IsNullOrEmpty(assetPath) ? DefaultBakePath(font) : assetPath;
            if (IsReadOnly(dst))
            {
                Debug.LogError($"[Bitbox UI] Can't save {dst}: it's in a read-only package. Pass a path under Assets/.", font);
                return null;
            }

            PixelGrid grid = DetectPixelGrid(font);
            if (!grid.Found)
            {
                Debug.LogWarning($"[Bitbox UI] {font.name}: couldn't find a pixel grid in its glyphs, so it may not be " +
                                 $"a pixel font. Using {NativePointSize}pt; it may look uneven.", font);
                grid = new PixelGrid { Found = false, NativePointSize = NativePointSize, SamplingPointSize = NativePointSize, TexelsPerPixel = 1f };
            }
            return Build(font, dst, grid.SamplingPointSize, grid.TexelsPerPixel, null);
        }

        /// <summary>How a pixel font maps onto point sizes.</summary>
        public struct PixelGrid
        {
            public bool Found;
            /// <summary>Point size at which one font pixel is one unit (may be fractional, e.g. 8.8).</summary>
            public float NativePointSize;
            /// <summary>Whole point size to rasterize the atlas at.</summary>
            public int SamplingPointSize;
            /// <summary>Atlas texels per font pixel (1 when the native size is whole).</summary>
            public float TexelsPerPixel;
            public override string ToString() => Found
                ? $"native {NativePointSize:0.###}pt, sampled at {SamplingPointSize}pt ({TexelsPerPixel:0.###} texels/pixel)"
                : "no pixel grid";
        }

        /// <summary>
        /// Find the size of one font pixel from the glyph outlines. Works for fonts whose native size is
        /// fractional (e.g. a 1000-unit em with 113.6-unit pixels = 8.8pt), which no whole point size fits.
        /// </summary>
        public static PixelGrid DetectPixelGrid(Font font)
        {
            EnsureFontData(font);
            const int probeSize = 1000;
            if (FontEngine.LoadFontFace(font, probeSize) != FontEngineError.Success) return default;

            // Glyph measurements in pixels at 1000pt; in a pixel font they're all multiples of one pixel.
            var values = new System.Collections.Generic.List<float>();
            foreach (char c in "AHMWXIgjpqyxl0158?%.")
            {
                if (!FontEngine.TryGetGlyphWithUnicodeValue(c, GlyphLoadFlags.LOAD_NO_HINTING, out Glyph g) || g.index == 0) continue;
                var m = g.metrics;
                if (m.width <= 0f) continue;
                // Skip near-zero values: rounding noise in the font file (e.g. a 0.01-pixel bearing) would
                // otherwise pass for the smallest measurement. 4 units at 1000pt is half a pixel even at 128pt.
                foreach (float v in new[] { m.width, m.height, m.horizontalBearingX, m.horizontalBearingY, m.horizontalAdvance })
                    if (Mathf.Abs(v) > 4f) values.Add(Mathf.Abs(v));
            }
            if (values.Count == 0) return default;

            float smallest = float.MaxValue;
            foreach (float v in values) smallest = Mathf.Min(smallest, v);

            // Largest pixel size that every measurement is (nearly) a whole multiple of.
            float pixel = -1f;
            for (int k = 1; k <= 12 && pixel < 0f; k++)
            {
                float p = smallest / k;
                if (probeSize / p > 128f) break;
                bool fits = true;
                foreach (float v in values)
                    if (Mathf.Abs(v / p - Mathf.Round(v / p)) > 0.06f) { fits = false; break; }
                if (fits) pixel = p;
            }
            if (pixel < 0f) return default;

            // Least-squares refinement over all measurements (font units are rounded per glyph).
            float num = 0f, den = 0f;
            foreach (float v in values) { float n = Mathf.Round(v / pixel); num += v * n; den += n * n; }
            pixel = num / den;

            float native = probeSize / pixel;
            if (Mathf.Abs(native - Mathf.Round(native)) < 0.02f)
            {
                int n = Mathf.RoundToInt(native);
                return new PixelGrid { Found = true, NativePointSize = n, SamplingPointSize = n, TexelsPerPixel = 1f };
            }

            // Fractional native size: rasterize at the whole size whose texels-per-pixel is nearest a whole
            // number (≥3 texels per pixel, so sampling each pixel's centre is robust to a stray texel).
            int bestSize = Mathf.CeilToInt(native * 4f);
            float bestErr = float.MaxValue;
            for (int s = Mathf.CeilToInt(native * 3f); s <= Mathf.CeilToInt(native * 10f); s++)
            {
                float tpp = s / native, err = Mathf.Abs(tpp - Mathf.Round(tpp));
                if (err < bestErr - 0.005f) { bestErr = err; bestSize = s; }
            }
            return new PixelGrid { Found = true, NativePointSize = native, SamplingPointSize = bestSize, TexelsPerPixel = bestSize / native };
        }

        /// <summary>Build a font sampled at its native whole point size (one texel per font pixel).</summary>
        public static TMP_FontAsset Build(Font font, string assetPath, int nativePointSize,
                                          System.Func<FaceInfo, FaceInfo> adjustMetrics)
            => Build(font, assetPath, nativePointSize, 1f, adjustMetrics);

        /// <summary>
        /// Build (or rebuild in place, keeping references) a crisp bitmap TMP font asset rasterized at
        /// <paramref name="samplingPointSize"/>, with <paramref name="texelsPerPixel"/> atlas texels per font
        /// pixel. When that isn't 1, the face's point size and scale are set so that at the native point
        /// size one font pixel is still one unit. <paramref name="adjustMetrics"/> may override face
        /// metrics; when null, whole-pixel metrics are derived from the glyphs.
        /// </summary>
        public static TMP_FontAsset Build(Font font, string assetPath, int samplingPointSize, float texelsPerPixel,
                                          System.Func<FaceInfo, FaceInfo> adjustMetrics)
        {
            EnsureFontData(font);
            string charset = BuildCharacterSet();
            int notInFont = CountMissing(font, samplingPointSize, charset);

            // Smallest atlas that holds every glyph the font has.
            TMP_FontAsset fontAsset = null;
            string missing = "";
            foreach (int atlasSize in new[] { 256, 512, 1024, 2048, 4096 })
            {
                if (fontAsset) Object.DestroyImmediate(fontAsset);
                // Dynamic first so characters can be added from the source file, then frozen to Static.
                fontAsset = TMP_FontAsset.CreateFontAsset(
                    font, samplingPointSize, 1, GlyphRenderMode.RASTER_HINTED, atlasSize, atlasSize,
                    AtlasPopulationMode.Dynamic, enableMultiAtlasSupport: false);
                if (fontAsset == null)
                {
                    Debug.LogError($"[Bitbox UI] Couldn't create a font asset from {font.name}.", font);
                    return null;
                }
                fontAsset.TryAddCharacters(charset, out missing);
                if ((missing?.Length ?? 0) <= notInFont) break;
            }

            fontAsset.name = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            AddSpaceIfMissing(fontAsset, texelsPerPixel);

            FaceInfo fi = fontAsset.faceInfo;
            fi = adjustMetrics != null ? adjustMetrics(fi) : WholePixelMetrics(fontAsset, fi, texelsPerPixel);
            if (!Mathf.Approximately(texelsPerPixel, 1f))
            {
                // TMP scales glyphs by fontSize / pointSize * scale, so at fontSize = native size
                // a glyph's texel measurements shrink by 1/texelsPerPixel: one font pixel = one unit.
                fi.pointSize = samplingPointSize / texelsPerPixel;
                fi.scale = 1f / texelsPerPixel;
            }
            fontAsset.faceInfo = fi;
            fontAsset.atlasPopulationMode = AtlasPopulationMode.Static;

            Texture2D atlas = fontAsset.atlasTexture;
            atlas.filterMode = FilterMode.Point;
            atlas.wrapMode = TextureWrapMode.Clamp;
            atlas.anisoLevel = 0;
            atlas.name = fontAsset.name + " Atlas";
            fontAsset.material.name = fontAsset.name + " Material";

            // Rebuild in place when the asset exists, so scene references survive.
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(assetPath);
            if (existing != null)
            {
                foreach (var sub in AssetDatabase.LoadAllAssetRepresentationsAtPath(assetPath))
                    Object.DestroyImmediate(sub, true);

                EditorUtility.CopySerialized(fontAsset, existing);
                existing.name = fontAsset.name;
                AssetDatabase.AddObjectToAsset(atlas, existing);
                AssetDatabase.AddObjectToAsset(fontAsset.material, existing);
                existing.atlasTextures = new[] { atlas };
                existing.material = fontAsset.material;
                existing.ReadFontAssetDefinition();
                EditorUtility.SetDirty(existing);
                Object.DestroyImmediate(fontAsset);
                fontAsset = existing;
            }
            else
            {
                AssetDatabase.CreateAsset(fontAsset, assetPath);
                AssetDatabase.AddObjectToAsset(atlas, fontAsset);
                AssetDatabase.AddObjectToAsset(fontAsset.material, fontAsset);
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(assetPath);

            Debug.Log($"[Bitbox UI] Built {assetPath} sampled at {samplingPointSize}pt ({texelsPerPixel:0.###} texels/pixel): " +
                      $"{fontAsset.characterTable.Count} characters, {fontAsset.atlasWidth}² atlas" +
                      (string.IsNullOrEmpty(missing) ? "" : $", {missing.Length} not in font"), fontAsset);
            return fontAsset;
        }

        /// <summary>
        /// Whole-pixel ascent/descent/line height from the glyphs actually in the asset. Values stay in
        /// atlas texels (TMP's units for the face) but are rounded to whole font pixels.
        /// </summary>
        static FaceInfo WholePixelMetrics(TMP_FontAsset fa, FaceInfo fi, float t)
        {
            float top = 0f, bottom = 0f;
            foreach (var g in fa.glyphTable)
            {
                if (g.metrics.height <= 0f) continue;
                top = Mathf.Max(top, g.metrics.horizontalBearingY);
                bottom = Mathf.Min(bottom, g.metrics.horizontalBearingY - g.metrics.height);
            }

            float Bearing(char c, float fallback) =>
                fa.characterLookupTable.TryGetValue(c, out var ch) ? ch.glyph.metrics.horizontalBearingY : fallback;
            float Px(float texels) => Mathf.Round(texels / t) * t;   // nearest whole font pixel, in texels

            fi.ascentLine = Mathf.Ceil(top / t - 0.05f) * t;
            fi.descentLine = Mathf.Floor(bottom / t + 0.05f) * t;
            fi.lineHeight = Mathf.Max(Px(fi.lineHeight), fi.ascentLine - fi.descentLine);
            fi.capLine = Px(Bearing('H', fi.capLine));
            fi.meanLine = Px(Bearing('x', fi.meanLine));
            fi.underlineOffset = Px(fi.underlineOffset);
            fi.underlineThickness = Mathf.Max(t, Px(fi.underlineThickness));
            fi.strikethroughOffset = Px(fi.meanLine * 0.5f);
            fi.strikethroughThickness = fi.underlineThickness;
            fi.superscriptOffset = Px(fi.superscriptOffset);
            fi.subscriptOffset = Px(fi.subscriptOffset);
            fi.tabWidth = Px(fi.tabWidth);
            return fi;
        }

        /// <summary>
        /// Some pixel fonts ship without a space character. Add an invisible one so spaces don't fall back
        /// to another font or get replaced by a placeholder: half the average lowercase advance, rounded
        /// to whole font pixels.
        /// </summary>
        static void AddSpaceIfMissing(TMP_FontAsset fa, float t)
        {
            fa.ReadFontAssetDefinition();
            foreach (var c in fa.characterTable) if (c.unicode == ' ') return;

            float sum = 0f; int n = 0; uint maxIndex = 0;
            foreach (var g in fa.glyphTable) maxIndex = System.Math.Max(maxIndex, g.index);
            foreach (var c in fa.characterTable)
                if (c.unicode >= 'a' && c.unicode <= 'z' && c.glyph != null) { sum += c.glyph.metrics.horizontalAdvance; n++; }
            float advance = n > 0 ? Mathf.Max(1f, Mathf.Round(sum / n * 0.5f / t)) * t : 4f * t;

            var glyph = new Glyph(maxIndex + 1, new GlyphMetrics(0f, 0f, 0f, 0f, advance), new GlyphRect(0, 0, 0, 0), 1f, 0);
            fa.glyphTable.Add(glyph);
            fa.characterTable.Add(new TMP_Character(' ', fa, glyph));
            fa.ReadFontAssetDefinition();
            Debug.Log($"[Bitbox UI] {fa.name}: font has no space character; added one {advance / t:0} pixels wide.", fa);
        }

        /// <summary>Characters of <paramref name="charset"/> the font has no glyph for.</summary>
        static int CountMissing(Font font, int pointSize, string charset)
        {
            if (FontEngine.LoadFontFace(font, pointSize) != FontEngineError.Success) return 0;
            int n = 0;
            foreach (char c in charset)
                if (!FontEngine.TryGetGlyphWithUnicodeValue(c, GlyphLoadFlags.LOAD_NO_HINTING, out Glyph g) || g.index == 0) n++;
            return n;
        }

        static void EnsureFontData(Font font)
        {
            // TMP needs the outline data to rasterize.
            string path = AssetDatabase.GetAssetPath(font);
            if (AssetImporter.GetAtPath(path) is TrueTypeFontImporter importer && !importer.includeFontData)
            {
                importer.includeFontData = true;
                importer.SaveAndReimport();
            }
        }

        static string BuildCharacterSet()
        {
            var sb = new StringBuilder();
            for (int c = 32; c < 127; c++) sb.Append((char)c);    // ASCII
            for (int c = 160; c < 384; c++) sb.Append((char)c);   // Latin-1 + Latin Extended-A
            sb.Append("‘’“”–—…•€™←↑→↓");
            return sb.ToString();
        }
    }
}
