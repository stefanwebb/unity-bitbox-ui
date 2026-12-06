using UnityEngine;

namespace BitboxUI
{
    /// <summary>
    /// Shows a TMP_FontAsset field as a dropdown of the project's pixel (bitmap) font assets.
    /// </summary>
    public class PixelFontAttribute : PropertyAttribute
    {
        /// <summary>Label for the empty choice, e.g. "Canvas Font". Null = no empty choice.</summary>
        public readonly string NoneLabel;

        public PixelFontAttribute(string noneLabel = "Canvas Font") { NoneLabel = noneLabel; }
    }
}
