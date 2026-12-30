using UnityEditor;
using UnityEngine;

namespace Vargsund.EditorTools
{
    /// <summary>無人実行（-batchmode）の間はスピーカーから音を出さない。VARGSUND_SOUND=1 の時だけ鳴らす。</summary>
    [InitializeOnLoad]
    static class SilentBatchMode
    {
        static SilentBatchMode()
        {
            if (!Application.isBatchMode || System.Environment.GetEnvironmentVariable("VARGSUND_SOUND") == "1") return;
            Mute();
            EditorApplication.playModeStateChanged += _ => Mute();
            EditorApplication.update += Mute;
        }

        static void Mute()
        {
            bool file = SessionState.GetBool("MovieToFile", false);      // 動画の撮影中は AudioRenderer がスピーカーへの出力を止めている
            if (EditorUtility.audioMasterMute == file) EditorUtility.audioMasterMute = !file;
        }
    }
}
