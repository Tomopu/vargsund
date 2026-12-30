using UnityEngine;
using UnityEngine.Rendering;

namespace Vargsund.World
{
    /// <summary>人物の足もとに柔らかい接地の暗がりを置く。人物の根元に付けるだけで動く。遠い個体は描かない。</summary>
    public sealed class GroundContact : MonoBehaviour
    {
        [SerializeField] Material material; public float width = .95f, maxDistance = 30, maxHeight = .8f; public LayerMask ground = ~0;
        static Mesh quad; MaterialPropertyBlock block; static readonly int S = Shader.PropertyToID("_Strength"); readonly RaycastHit[] hits = new RaycastHit[8];
        void LateUpdate()
        {
            var cam = Camera.main; if (!cam || !material || (cam.transform.position - transform.position).sqrMagnitude > maxDistance * maxDistance) return;
            int n = Physics.RaycastNonAlloc(transform.position + Vector3.up * .5f, Vector3.down, hits, .5f + maxHeight, ground, QueryTriggerInteraction.Ignore), b = -1; for (int i = 0; i < n; i++) if (!hits[i].transform.IsChildOf(transform.root) && (b < 0 || hits[i].distance < hits[b].distance)) b = i; if (b < 0) return;
            if (!quad) { quad = new Mesh { vertices = new[] { new Vector3(-.5f, 0, -.5f), new Vector3(-.5f, 0, .5f), new Vector3(.5f, 0, .5f), new Vector3(.5f, 0, -.5f) }, uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } }; quad.RecalculateBounds(); }
            block ??= new MaterialPropertyBlock(); block.SetFloat(S, .85f * Mathf.Clamp01(1 - Mathf.Max(0, hits[b].distance - .5f) / maxHeight)); var m = Matrix4x4.TRS(hits[b].point + hits[b].normal * .015f, Quaternion.FromToRotation(Vector3.up, hits[b].normal), new Vector3(width, 1, width));
            Graphics.RenderMesh(new RenderParams(material) { matProps = block, shadowCastingMode = ShadowCastingMode.Off, receiveShadows = false }, quad, 0, m);
        }
    }
}
