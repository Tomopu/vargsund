using UnityEngine;

namespace Vargsund.App
{
    /// <summary>大きな出来事の見た目に使う形と材質。EventShapesBuilder が Resources/EventShapes.asset に作る。</summary>
    public sealed class EventShapes : ScriptableObject
    {
        public Mesh vehicle, crate; public Material vehicleMat, crateMat, plume;
    }
}
