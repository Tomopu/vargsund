using System;
using System.IO;
using UnityEngine;
using Vargsund.Core;

namespace Vargsund.Game
{
    /// <summary>
    /// 記録の読み書き。別名で書き終えてから入れ替えるので、途中で落ちても前の記録が残る。
    /// JsonUtility は null の品物を空の品物として書くため、読んだ後に null へ戻す。
    /// </summary>
    public sealed class SaveFile
    {
        readonly string path;
        public SaveFile(string directory) => path = Path.Combine(directory, "chronicle.json");

        [Serializable] sealed class Wrapper { public bool Alive; public Chronicle Data; }

        public void Write(Chronicle c)
        {
            // 書けなくても遊びは止めない（空き容量切れなど）。次の保存でまた試す
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string next = path + ".new";
                File.WriteAllText(next, JsonUtility.ToJson(new Wrapper { Alive = c.Current != null, Data = c }));
                if (File.Exists(path)) File.Replace(next, path, path + ".old");
                else File.Move(next, path);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogError($"記録を保存できない: {e.Message}"); }
        }

        public Chronicle Read()
        {
            foreach (string p in new[] { path, path + ".old" })
            {
                if (!File.Exists(p)) continue;
                try
                {
                    var w = JsonUtility.FromJson<Wrapper>(File.ReadAllText(p));
                    if (w?.Data == null || w.Data.Version != Chronicle.CurrentVersion) continue;
                    if (!w.Alive) w.Data.Current = null;
                    else Clean(w.Data.Current);
                    return w.Data;
                }
                catch (ArgumentException e) { Debug.LogWarning($"記録を読めない: {Path.GetFileName(p)} {e.Message}"); }
            }
            return new Chronicle();
        }

        static void Clean(Life life)
        {
            if (string.IsNullOrEmpty(life.Body.CauseOfDeath)) life.Body.CauseOfDeath = null;
            life.Pack.Held = Real(life.Pack.Held);
            life.Pack.Coat = Real(life.Pack.Coat);
            life.Pack.Bag = Real(life.Pack.Bag);
            life.Pack.Back = Real(life.Pack.Back);
            life.Pack.Hip = Real(life.Pack.Hip);
            life.Pack.Head = Real(life.Pack.Head);
            life.Pack.Vest = Real(life.Pack.Vest);
            life.Pack.Gloves = Real(life.Pack.Gloves);
            life.Pack.Trousers = Real(life.Pack.Trousers);
            life.Pack.Shoes = Real(life.Pack.Shoes);
        }

        static ItemStack Real(ItemStack s) => s == null || string.IsNullOrEmpty(s.Id) ? null : s;
    }
}
