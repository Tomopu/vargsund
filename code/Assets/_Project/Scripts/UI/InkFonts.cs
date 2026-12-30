using UnityEngine;

namespace Vargsund.UI
{
    /// <summary>紙の文字に使う書体。Art/Fonts のファイルを直接指すので、どの端末でも同じ字になる。</summary>
    public sealed class InkFonts : ScriptableObject
    {
        public Font Klee, KleeBold, Kurenaido, Elite; static InkFonts all;
        public static InkFonts All => all != null ? all : all = Resources.Load<InkFonts>("ink_fonts");
    }
}
