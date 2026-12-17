using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace FPSLAN.EditorTools
{
    /// <summary>
    /// Folha de verificação de rig: amostra as animações de uma personagem montada (Resources/Characters/&lt;id&gt;.prefab)
    /// e fotografa-as de frente e de lado numa cena de pré-visualização. Grava em Temp/captures/&lt;id&gt;_sheet.png.
    /// </summary>
    public static class RigCheckSheet
    {
        const int W = 320, H = 400;

        [MenuItem("FPS-LAN/Debug: folha de animações da Riot (shotgunner)", priority = 64)]
        static void Riot() => Build("shotgunner");

        [MenuItem("FPS-LAN/Debug: folha de animações do Lince (sniper)", priority = 65)]
        static void Lince() => Build("sniper");

        public static string Build(string id)
        {
            var prefab = Resources.Load<GameObject>("Characters/" + id);
            if (prefab == null) { Debug.LogError("[Folha] Falta Resources/Characters/" + id); return null; }
            var scene = EditorSceneManager.NewPreviewScene();
            var go = (GameObject)Object.Instantiate(prefab);
            SceneManager_Move(go, scene);
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity;
            foreach (var mb in go.GetComponentsInChildren<MonoBehaviour>(true)) mb.enabled = false;
            var anim = go.GetComponentInChildren<Animator>();
            var clips = anim.runtimeAnimatorController.animationClips
                .Where(c => !c.name.StartsWith("__preview__")).GroupBy(c => c.name).Select(g => g.First()).ToList();
            var want = new[] { "idle", "walk", "run", "jump", "death" };
            clips = clips.OrderBy(c => { int i = System.Array.FindIndex(want, w => c.name.ToLowerInvariant().Contains(w)); return i < 0 ? 99 : i; }).ToList();

            var lightGo = new GameObject("L"); SceneManager_Move(lightGo, scene);
            var light = lightGo.AddComponent<Light>(); light.type = LightType.Directional; light.intensity = 1.3f;
            lightGo.transform.rotation = Quaternion.Euler(40, 150, 0);
            var floor = GameObject.CreatePrimitive(PrimitiveType.Plane); SceneManager_Move(floor, scene);
            floor.transform.localScale = Vector3.one * 0.6f;
            var camGo = new GameObject("C"); SceneManager_Move(camGo, scene);
            var cam = camGo.AddComponent<Camera>();
            cam.scene = scene; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.78f, 0.81f, 0.86f);
            cam.fieldOfView = 30; cam.nearClipPlane = 0.05f;
            var rt = new RenderTexture(W, H, 24); cam.targetTexture = rt;

            var shots = new List<(string label, float t01)>();
            var cols = new List<Texture2D>();
            int rows = 0;
            var sheetCells = new List<(AnimationClip clip, float t)>();
            foreach (var c in clips)
            {
                var times = c.name.ToLowerInvariant().Contains("death") ? new[] { 0.35f, 0.99f } : new[] { 0.1f, 0.6f };
                foreach (var t in times) sheetCells.Add((c, t));
            }
            var views = new[] { ("frente", new Vector3(0.35f, 0, -1f)), ("lado", new Vector3(1f, 0, -0.15f)) };
            var sheet = new Texture2D(W * sheetCells.Count, H * views.Length, TextureFormat.RGB24, false);
            anim.applyRootMotion = false;
            var ctrl = anim.runtimeAnimatorController; anim.runtimeAnimatorController = null;
            try
            {
                for (int i = 0; i < sheetCells.Count; i++)
                {
                    var (clip, t) = sheetCells[i];
                    anim.Rebind();
                    var graph = PlayableGraph.Create("folha");
                    graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    var output = AnimationPlayableOutput.Create(graph, "o", anim);
                    var p = AnimationClipPlayable.Create(graph, clip);
                    p.SetApplyFootIK(true);
                    output.SetSourcePlayable(p);
                    graph.Play();
                    p.SetTime(t * clip.length);
                    graph.Evaluate(0f);
                    var center = go.transform.position + Vector3.up * 0.9f;
                    for (int v = 0; v < views.Length; v++)
                    {
                        var dir = views[v].Item2.normalized;
                        float dist = 2.1f / (2f * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad)) * 1.15f;
                        cam.transform.position = center - dir * dist;
                        cam.transform.LookAt(center);
                        cam.Render();
                        RenderTexture.active = rt;
                        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
                        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0); tex.Apply();
                        sheet.SetPixels(i * W, (views.Length - 1 - v) * H, W, H, tex.GetPixels());
                        Object.DestroyImmediate(tex);
                    }
                    graph.Destroy();
                }
            }
            finally
            {
                anim.runtimeAnimatorController = ctrl;
                RenderTexture.active = null;
            }
            sheet.Apply();
            var dirOut = Path.Combine(Directory.GetCurrentDirectory(), "Temp", "captures");
            Directory.CreateDirectory(dirOut);
            var path = Path.Combine(dirOut, id + "_sheet.png");
            File.WriteAllBytes(path, sheet.EncodeToPNG());
            File.WriteAllText(Path.Combine(dirOut, id + "_sheet.txt"),
                string.Join("\n", sheetCells.Select((c, i) => i + ": " + c.clip.name + " @" + c.t.ToString("0.00"))));
            cam.targetTexture = null; rt.Release();
            EditorSceneManager.ClosePreviewScene(scene);
            Debug.Log("[Folha] " + path);
            return path;
        }

        static void SceneManager_Move(GameObject g, UnityEngine.SceneManagement.Scene s) =>
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(g, s);

        static Bounds Bounds(GameObject g)
        {
            var rs = g.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var b = new Bounds(g.transform.position + Vector3.up * 0.9f, Vector3.one * 0.5f);
            bool first = true;
            foreach (var r in rs)
            {
                if (!r.enabled || r.sharedMesh == null) continue;
                var m = new Mesh(); r.BakeMesh(m, true);
                foreach (var p in m.vertices)
                {
                    var w = r.transform.TransformPoint(p);
                    if (first) { b = new Bounds(w, Vector3.zero); first = false; } else b.Encapsulate(w);
                }
                Object.DestroyImmediate(m);
            }
            return b;
        }
    }
}
