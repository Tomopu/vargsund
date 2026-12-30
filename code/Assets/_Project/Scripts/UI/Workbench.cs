using System.Collections.Generic;

namespace Vargsund.UI
{
    /// <summary>作るのに要る物1つ。品物なら Item、火や水などその場の条件なら Icon と Word。</summary>
    public struct CraftPart
    {
        public string Item, Icon, Word; public int Have, Need;
        /// <summary>道具や、その場の条件。作っても減らない。</summary>
        public bool Kept;
        public bool Met => Have >= Need;
    }

    /// <summary>作れる物1つ。Id は一覧の中で重ならない名前、Gives はできる品物、Word は何をするか（make.*）。</summary>
    public sealed class CraftItem
    {
        public string Id, Gives, Word; public int Count = 1; public float Seconds;
        /// <summary>音が感染者に届くか。</summary>
        public bool Loud;
        public readonly List<CraftPart> Parts = new List<CraftPart>();
        /// <summary>今できない理由（tell.*）。できる時は null。</summary>
        public string Why;
        public bool Ready => Why == null;
    }

    /// <summary>
    /// 作る画面が仕組みに求めること。進み具合・中断・終わりは WorldRun.Doing（LongAct）を見るので、ここには無い。
    /// Hud.Bench に入れると、持ち物の画面に「作る」が出る。
    /// </summary>
    public interface IWorkbench
    {
        /// <summary>今の持ち物から考えられる物を並べる。材料を1つも持っていない物は入れない。</summary>
        void List(List<CraftItem> to);
        /// <summary>始める。WorldRun.Doing が動き出したら true。材料は、作り終えた時に減る。</summary>
        bool Begin(CraftItem item);
    }
}
