using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem.EnhancedTouch;

namespace Vargsund.UI
{
    /// <summary>指の動き。1本目で選ぶ・送る・引っぱる、2本目は引っぱっている間の「回す」に使う。座標は画面の画素。</summary>
    public struct Finger { public int Id; public Vector2 At, From; public bool Began, Ended; }

    public sealed class UiPointer
    {
        readonly List<Finger> now = new List<Finger>();
        /// <summary>試験用。入れると、本物の指の代わりに使う。</summary>
        public List<Finger> Fake;

        public List<Finger> Read()
        {
            if (Fake != null) return Fake;
            now.Clear(); if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
            foreach (var t in UnityEngine.InputSystem.EnhancedTouch.Touch.activeTouches) now.Add(new Finger { Id = t.touchId, At = t.screenPosition, From = t.startScreenPosition, Began = t.began, Ended = t.ended });
            return now;
        }
    }
}
