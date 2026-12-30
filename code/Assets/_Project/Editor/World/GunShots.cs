using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Vargsund.World.EditorTools
{
    /// <summary>銃のプレハブを、ゲームの場面の光と WorldRun と同じカメラの設定で撮る（右・斜め後ろ・覗いた画・遠い形）。</summary>
    public static class GunShots
    {
        const float Open = 95, Push = .022f; // 弾倉を開く角度、排莢の棒を押す量
        /// <summary>-gun 名前（コンマ区切りで複数）。無ければ全部。</summary>
        static bool Want(string id) { var o = GunBuilder.Only(); return o == null || o.Split(',').Contains(id); }
        public static void Run()
        {
            EditorSceneManager.OpenScene(WorldBuilder.Scene); var env = Object.FindFirstObjectByType<WorldEnvironment>(); env.Snap(11.5f, Weather.Overcast); var data = Object.FindFirstObjectByType<WorldScatter>().data; var cam = WorldShots.Cam(); cam.nearClipPlane = .01f; var at = new Vector3(14, data.Height(14, -112) + 1.6f, -112);
            foreach (var p in Directory.GetFiles("Assets/_Project/Resources/Guns", "*.prefab"))
            {
                var id = Path.GetFileNameWithoutExtension(p); if (!Want(id)) continue; var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(p)); g.transform.SetPositionAndRotation(at, Quaternion.Euler(0, -13, 0)); var t = g.transform; Transform F(string n) => t.Find(n); var rs = g.GetComponentsInChildren<Renderer>().Where(r => r.name != "far").ToArray(); var b = new Bounds(rs[0].bounds.center, Vector3.zero); foreach (var r in rs) b.Encapsulate(r.bounds); var c = b.center; float len = Mathf.Max(.2f, (F("muzzle").position - F("eye").position).magnitude > .9f ? 1.0f : .26f), full = rs.Max(r => t.InverseTransformPoint(r.bounds.max).magnitude); len = Mathf.Max(len, full * 1.15f); string n = "../guns/unity_" + id; Object.DestroyImmediate(g.GetComponent<LODGroup>()); var far = g.GetComponentsInChildren<Renderer>().FirstOrDefault(r => r.name == "far"); if (far) far.enabled = false;
                void S(string k, Vector3 d, float dist, float fov) => WorldShots.Shoot(cam, n + k, c + d.normalized * dist, c, fov); S("_side", t.right, len * 1.5f, 32); S("_left", -t.right, len * 1.5f, 32); S("_rear", t.right * .8f - t.forward + Vector3.up * .55f, len * 1.35f, 36); S("_front", t.right + t.forward * .8f + Vector3.up * .3f, len * 1.35f, 36);
                var to = F("sight_front") ? (F("sight_front").position - F("sight_rear").position).normalized : t.forward; var e = F("eye").position - to * .04f; WorldShots.Shoot(cam, n + "_aim", e, e + to, 32);
                // 晴れと、夜の懐中電灯（Lamp.cs と同じ強さ・色・角度。9 m 先から。覗いた画は手元のこぼれ光だけ）
                env.Snap(10.5f, Weather.Clear); S("_side_sun", t.right, len * 1.5f, 32); S("_rear_sun", t.right * .8f - t.forward + Vector3.up * .55f, len * 1.35f, 36); WorldShots.Shoot(cam, n + "_aim_sun", e, e + to, 32);
                env.Snap(23, Weather.Overcast); Light Lm(LightType k, float range, float power, Vector3 q) { var l = new GameObject("lamp").AddComponent<Light>(); l.type = k; l.range = range; l.intensity = power; l.color = new Color(1, .93f, .8f); l.spotAngle = 44; l.innerSpotAngle = 12; l.shadows = LightShadows.None; l.transform.position = q; l.transform.LookAt(c); return l; }
                void Night(string k, Vector3 d, float dist, float fov) { d.Normalize(); var l = Lm(LightType.Spot, 48, 300, c + d * 9 + Vector3.up * .6f); S(k, d, dist, fov); Object.DestroyImmediate(l.gameObject); } Night("_side_night", t.right, len * 1.5f, 32); Night("_rear_night", t.right * .8f - t.forward + Vector3.up * .55f, len * 1.35f, 36); var sp = Lm(LightType.Point, 3.2f, .22f, e + Vector3.up * .08f + t.right * .2f + to * .3f); WorldShots.Shoot(cam, n + "_aim_night", e, e + to, 32); Object.DestroyImmediate(sp.gameObject); env.Snap(11.5f, Weather.Overcast);
                // 動く部品: 遊底を下げ、撃鉄を起こし、弾倉を抜く
                void Mv(string k, Vector3 d, float deg) { var q = F(k); if (!q) return; q.localPosition += d; q.localRotation = Quaternion.Euler(deg, 0, 0) * q.localRotation; } bool hand = F("slide"); var cr = F("crane"); bool nine = id == "pistol"; Mv("slide", Vector3.back * (nine ? .035f : .045f), 0); if (nine) Mv("barrel", new Vector3(0, -.0038f, -.003f), -2.18f); Mv("bolt", Vector3.back * .09f, 0); Mv("hammer", Vector3.zero, -38); Mv("trigger", Vector3.zero, 12); Mv("magazine", hand ? new Vector3(0, -.115f, -.03795f) : new Vector3(0, -.03f, .02f), hand ? 0 : -24); S("_move", t.right, len * 1.5f, 32); if (hand) S("_move_rear", t.right * .8f - t.forward + Vector3.up * .3f, len * 1.6f, 36);
                if (cr)
                {   // 回転式: 腕の軸で弾倉と排莢の棒をいっしょに左へ開き、棒を後ろへ押す
                    var ax = cr.position; var qo = Quaternion.AngleAxis(Open, t.forward); foreach (var k in new[] { "crane", "cylinder", "rounds", "ejector" }) { var q = F(k); if (!q) continue; q.SetPositionAndRotation(ax + qo * (q.position - ax), qo * q.rotation); }
                    S("_open", -t.right + t.forward * .7f + Vector3.up * .35f, len * 1.35f, 36); S("_open_rear", -t.right * .7f - t.forward + Vector3.up * .5f, len * 1.35f, 36); var rd = F("rounds"); if (rd) { rd.gameObject.SetActive(false); S("_open_empty", -t.right * .7f - t.forward + Vector3.up * .5f, len * 1.35f, 36); } F("ejector").position -= t.forward * Push; S("_eject", -t.right + t.forward * .7f + Vector3.up * .35f, len * 1.35f, 36);
                } foreach (var r in rs) r.enabled = false; if (far) { far.enabled = true; S("_far", t.right, len * 1.5f, 32); } Object.DestroyImmediate(g);
            }
        }
    }
}
