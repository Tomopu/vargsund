using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using Vargsund.Game;

namespace Vargsund.App
{
    /// <summary>アプリの入口。世界を読み込み、続きがあれば続きから、無ければ新しい生存者で始める。</summary>
    public sealed class GameBoot : MonoBehaviour
    {
        public const string World = "World";
        public GameObject PlayerLook;
        public GameObject[] InfectedLooks;
        public SoundBank Sounds;
        public static WorldRun Run { get; private set; }
        public static event System.Action<WorldRun> Ready;

        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            LanguageChoice.Load();
            Debug.developerConsoleEnabled = false; Debug.developerConsoleVisible = false;      // 記録はログで読む。画面には重ねない
            // シミュレータの音は Mac のスピーカーから出るので、確認中は鳴らさない。聴く時は VARGSUND_SOUND=1 で起動する
            if (System.Environment.GetEnvironmentVariable("SIMULATOR_UDID") != null && System.Environment.GetEnvironmentVariable("VARGSUND_SOUND") != "1") AudioListener.volume = 0;
            yield return SceneManager.LoadSceneAsync(World, LoadSceneMode.Single);
            yield return null;                       // 目印が登録されるのを待つ
            var run = new GameObject("Run").AddComponent<WorldRun>();
            run.PlayerLook = PlayerLook; run.InfectedLooks = InfectedLooks; run.Sounds = Sounds;
            bool range = GunRange.On; run.Begin(range ? System.IO.Path.Combine(Application.persistentDataPath, "range") : Application.persistentDataPath, unchecked((int)System.DateTime.UtcNow.Ticks));
            if (range) run.gameObject.AddComponent<GunRange>().Begin(run);
            Run = run;
            if (Debug.isDebugBuild && !Application.isEditor) run.gameObject.AddComponent<PerfLog>().Run = run;
            Ready?.Invoke(run);
            Debug.Log($"[Vargsund] started survivor={run.Game.Life.Number} infected={run.Infected.Count} loot={run.Loot.Spots}");
        }
    }
}
