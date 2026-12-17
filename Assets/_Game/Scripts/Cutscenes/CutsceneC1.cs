using System.Collections.Generic;
using UnityEngine;
using static FPSLAN.CutsceneDirector;

namespace FPSLAN
{
    /// <summary>
    /// The Pelourinho Heist · C1 "Chegada" (69 s). Roteiro em código, na Cidade Velha, com os modelos reais
    /// da Riot (shotgunner) e do Lince (sniper). As falas são provisórias (a rever pela equipa).
    /// </summary>
    public static class CutsceneC1
    {
        // Alturas do chão (a praia fica ligeiramente abaixo da praça).
        const float BeachY = -0.1f;
        const float SeaY = -1.6f;

        static readonly Vector3 RiotStart = new Vector3(-57.5f, BeachY, 3.2f);
        static readonly Vector3 LinceStart = new Vector3(-57.5f, BeachY, 1.1f);
        static readonly Vector3 RiotStop = new Vector3(-39.4f, BeachY, 7.2f);
        static readonly Vector3 LinceStop = new Vector3(-41.6f, BeachY, 4.2f);
        static readonly Vector3 GemTop = new Vector3(0f, 8.7f, 0f);

        public static CutsceneScript Create()
        {
            var s = new CutsceneScript { id = "C1_Chegada", duration = 69f, audioResource = "Cutscenes/C1_audio" };

            // ---------------------------------------------------------------- atores
            // Caminhada em dois troços com um corte de plano no meio (t=25): praia → degraus do muro → passeio.
            s.actors.Add(new ActorTrack
            {
                brawlerId = "shotgunner", walkParam = 2.2f, // Riot
                keys = Cat(new[] { new Key { t = 0f, pos = RiotStart, yaw = -90f }, new Key { t = 20f, pos = RiotStart, yaw = -90f }, new Key { t = 25f, pos = new Vector3(-51f, BeachY, 3.8f), yaw = 90f } },
                    Route(new Vector3(-45.6f, 0f, 5.5f), RiotStop, 25.001f, 30f, 90f), new[]
                {
                    new Key { t = 40.6f, pos = RiotStop,  yaw = 90f },
                    new Key { t = 42.4f, pos = RiotStop,  yaw = 216f },
                    new Key { t = 62.5f, pos = RiotStop,  yaw = 216f },
                    new Key { t = 64.3f, pos = RiotStop,  yaw = 100f },
                    new Key { t = 69f,   pos = RiotStop,  yaw = 100f },
                })
            });
            s.actors.Add(new ActorTrack
            {
                brawlerId = "sniper", walkParam = 2.2f, // Lince
                keys = Cat(new[] { new Key { t = 0f, pos = LinceStart, yaw = -90f }, new Key { t = 20.8f, pos = LinceStart, yaw = -90f }, new Key { t = 25f, pos = new Vector3(-52.1f, BeachY, 1.7f), yaw = 90f } },
                    Route(new Vector3(-48.2f, 0f, 3.0f), LinceStop, 25.001f, 29.9f, 20f), new[]
                {
                    new Key { t = 56f,   pos = LinceStop,  yaw = 20f },
                    new Key { t = 58f,   pos = LinceStop,  yaw = 90f },
                    new Key { t = 69f,   pos = LinceStop,  yaw = 90f },
                })
            });

            // ---------------------------------------------------------------- planos
            // 1 · mar ao pôr do sol, câmara desce do céu até ao mar (0–10)
            s.shots.Add(new Shot { start = 0f, duration = 10f, posA = new Vector3(-44f, 7.5f, 14f), posB = new Vector3(-60f, 2.4f, 12.5f),
                lookA = new Vector3(-150f, 42f, -8f), lookB = new Vector3(-150f, 6f, -4f), fovA = 54f, fovB = 46f, shake = 0.05f });
            // 2 · os dois de costas, a olhar o mar; empurra devagar (10–20)
            s.shots.Add(new Shot { start = 10f, duration = 10f, posA = new Vector3(-51.6f, 1.55f, 2.7f), posB = new Vector3(-54.6f, 1.4f, 2.35f),
                lookA = new Vector3(-62f, 1.85f, 2.1f), lookB = new Vector3(-62f, 1.9f, 2.1f), fovA = 44f, fovB = 40f, shake = 0.04f });
            // 3a · de frente: caminham na areia para a câmara, o pôr do sol atrás (20–25)
            s.shots.Add(new Shot { start = 20f, duration = 5f, linear = true, posA = new Vector3(-51.2f, 0.95f, 5.6f), posB = new Vector3(-46.9f, 1.05f, 6.0f),
                lookA = new Vector3(-57.3f, 0.95f, 2.2f), lookB = new Vector3(-51.6f, 0.95f, 2.8f), fovA = 40f, fovB = 38f, shake = 0.05f, dof = 0.7f });
            // 3b · do passeio: sobem os degraus do muro e entram na cidade (25–30)
            s.shots.Add(new Shot { start = 25f, duration = 5f, posA = new Vector3(-37.4f, 1.2f, 2.9f), posB = new Vector3(-36.5f, 1.3f, 2.7f),
                lookA = new Vector3(-46.6f, 0.75f, 4.4f), lookB = new Vector3(-40.5f, 0.7f, 5.8f), fovA = 40f, fovB = 38f, shake = 0.04f, dof = 0.35f });
            // 4 · Lince com o rádio, o mar ao fundo (30–40)
            s.shots.Add(new Shot { start = 30f, duration = 10f, posA = new Vector3(-39.5f, BeachY + 1.5f, 5.75f), posB = new Vector3(-39.9f, BeachY + 1.45f, 5.45f),
                lookA = new Vector3(-41.6f, BeachY + 1.32f, 4.25f), lookB = new Vector3(-41.6f, BeachY + 1.3f, 4.25f), fovA = 34f, fovB = 30f, shake = 0.02f, dof = 1f });
            // 5 · Riot responde (40–46.8)
            s.shots.Add(new Shot { start = 40f, duration = 6.8f, posA = new Vector3(-41.5f, BeachY + 1.28f, 5.85f), posB = new Vector3(-41.2f, BeachY + 1.27f, 6.05f),
                lookA = new Vector3(-39.4f, BeachY + 1.2f, 7.2f), lookB = new Vector3(-39.38f, BeachY + 1.22f, 7.2f), fovA = 33f, fovB = 30f, shake = 0.02f, dof = 1f });
            // 5b · contraplano: Lince responde (46.8–50)
            s.shots.Add(new Shot { start = 46.8f, duration = 3.2f, posA = new Vector3(-40.15f, BeachY + 1.42f, 5.7f), posB = new Vector3(-40.3f, BeachY + 1.4f, 5.6f),
                lookA = new Vector3(-41.6f, BeachY + 1.28f, 4.22f), lookB = new Vector3(-41.6f, BeachY + 1.28f, 4.22f), fovA = 31f, fovB = 29f, shake = 0.02f, dof = 1f });
            // 6 · a cidade à noite e a Gem a brilhar; título (50–60)
            s.shots.Add(new Shot { start = 50f, duration = 10f, posA = new Vector3(-34f, 11f, -12f), posB = new Vector3(-28f, 12f, -9.5f),
                lookA = new Vector3(0f, 8f, 0f), lookB = new Vector3(0f, 8.8f, 0f), fovA = 48f, fovB = 40f, shake = 0.04f });
            // 7 · Lince, perfil, a luz dourada ao fundo (60–69)
            s.shots.Add(new Shot { start = 60f, duration = 4.7f, posA = new Vector3(-39.7f, BeachY + 1.36f, 3.0f), posB = new Vector3(-40.2f, BeachY + 1.34f, 3.3f),
                lookA = new Vector3(-41.6f, BeachY + 1.33f, 4.2f), lookB = new Vector3(-41.6f, BeachY + 1.36f, 4.2f), fovA = 31f, fovB = 27f, shake = 0.015f, dof = 1f });
            // 8 · final: os dois de costas, a olhar o feixe da Gem por cima dos telhados (64.7–69)
            s.shots.Add(new Shot { start = 64.7f, duration = 4.3f, posA = new Vector3(-44.8f, 0.82f, 5.6f), posB = new Vector3(-44.2f, 0.8f, 5.6f),
                lookA = new Vector3(-30f, 3.0f, 4.8f), lookB = new Vector3(-30f, 3.4f, 4.8f), fovA = 50f, fovB = 47f, shake = 0.03f });

            // ---------------------------------------------------------------- falas (provisórias)
            s.cues.Add(new Cue { speaker = "LINCE", text = "Last chance to call this off.", t0 = 12f, t1 = 15.5f });
            s.cues.Add(new Cue { speaker = "RIOT", text = "Call it off? We just got here.", t0 = 16f, t1 = 19.6f });
            s.cues.Add(new Cue { speaker = "RIOT", text = "Keep up, babe.", t0 = 21.5f, t1 = 24.6f });
            s.cues.Add(new Cue { speaker = "LINCE", text = "Someone has to check the radio.", t0 = 25f, t1 = 29.2f });
            s.cues.Add(new Cue { speaker = "N.CAGE  (RÁDIO)", text = "The Gem sleeps beneath the Pelourinho.\nNobody has ever reached it.", t0 = 31.5f, t1 = 38.8f, color = new Color(0.62f, 0.96f, 1f) });
            s.cues.Add(new Cue { speaker = "RIOT", text = "Nobody's ever reached it?\nThen nobody's ever been us.", t0 = 41f, t1 = 46.6f });
            s.cues.Add(new Cue { speaker = "LINCE", text = "Or nobody who came back.", t0 = 47f, t1 = 49.8f });
            s.cues.Add(new Cue { speaker = "LINCE", text = "Too easy.", t0 = 61f, t1 = 64.6f });

            s.cards.Add(new TextCard { title = "CIDADE VELHA", subtitle = "19:42  ·  pôr do sol", t0 = 2.5f, t1 = 8.4f, left = true, yFrac = 0.72f, titleSize = 54, subtitleSize = 28, color = Color.white });
            s.cards.Add(new TextCard { title = "THE PELOURINHO HEIST", subtitle = "BETTER TOGETHER  ·  MISSÃO 1", t0 = 53.2f, t1 = 59.9f, yFrac = 0.3f, titleSize = 92, subtitleSize = 32, fade = 1.2f });

            s.fades.Add(new Vector2(0f, 1f)); s.fades.Add(new Vector2(1.2f, 0f));
            s.fades.Add(new Vector2(67.2f, 0f)); s.fades.Add(new Vector2(68.7f, 1f)); s.fades.Add(new Vector2(69f, 1f));

            // ---------------------------------------------------------------- hora do dia: pôr do sol → noite
            s.timeOfDay.Add(new TodKey { t = 0f, sunElevation = 7f, sunIntensity = 1.5f, sunColor = new Color(1f, 0.6f, 0.32f), skyTint = new Color(0.98f, 0.44f, 0.42f), exposure = 1.0f, atmosphere = 0.85f, sunSize = 0.04f,
                ambSky = new Color(0.55f, 0.46f, 0.62f), ambEquator = new Color(0.62f, 0.42f, 0.42f), ambGround = new Color(0.2f, 0.15f, 0.2f), fog = new Color(0.9f, 0.55f, 0.45f), fogDensity = 0.0045f });
            s.timeOfDay.Add(new TodKey { t = 30f, sunElevation = 3f, sunIntensity = 1.0f, sunColor = new Color(1f, 0.62f, 0.42f), skyTint = new Color(0.9f, 0.42f, 0.58f), exposure = 0.95f, atmosphere = 0.8f, sunSize = 0.036f,
                ambSky = new Color(0.4f, 0.38f, 0.58f), ambEquator = new Color(0.5f, 0.36f, 0.42f), ambGround = new Color(0.16f, 0.12f, 0.18f), fog = new Color(0.72f, 0.4f, 0.42f), fogDensity = 0.005f, moonIntensity = 0.05f });
            s.timeOfDay.Add(new TodKey { t = 46f, sunElevation = -4f, sunIntensity = 0.3f, sunColor = new Color(0.85f, 0.52f, 0.5f), skyTint = new Color(0.55f, 0.48f, 0.62f), exposure = 0.85f, atmosphere = 0.7f, sunSize = 0.03f,
                ambSky = new Color(0.22f, 0.24f, 0.45f), ambEquator = new Color(0.3f, 0.24f, 0.4f), ambGround = new Color(0.1f, 0.08f, 0.14f), fog = new Color(0.32f, 0.24f, 0.4f), fogDensity = 0.0055f, moonIntensity = 0.3f });
            s.timeOfDay.Add(new TodKey { t = 53f, sunElevation = -35f, sunIntensity = 0.04f, sunColor = new Color(0.1f, 0.14f, 0.38f), skyTint = new Color(0.5f, 0.5f, 0.6f), exposure = 0.5f, atmosphere = 1f, sunSize = 0f,
                ambSky = new Color(0.12f, 0.16f, 0.36f), ambEquator = new Color(0.14f, 0.15f, 0.3f), ambGround = new Color(0.05f, 0.05f, 0.1f), fog = new Color(0.07f, 0.09f, 0.2f), fogDensity = 0.006f, moonIntensity = 0.55f });
            s.timeOfDay.Add(new TodKey { t = 69f, sunElevation = -35f, sunIntensity = 0.04f, sunColor = new Color(0.1f, 0.14f, 0.38f), skyTint = new Color(0.5f, 0.5f, 0.6f), exposure = 0.5f, atmosphere = 1f, sunSize = 0f,
                ambSky = new Color(0.1f, 0.14f, 0.34f), ambEquator = new Color(0.12f, 0.13f, 0.28f), ambGround = new Color(0.04f, 0.04f, 0.09f), fog = new Color(0.06f, 0.08f, 0.19f), fogDensity = 0.006f, moonIntensity = 0.5f });

            // ---------------------------------------------------------------- props e luzes
            var boats = new List<Transform>(); var boatBase = new List<Vector3>();
            var botes = new List<Transform>(); var boteBase = new List<Vector3>(); var boteYaw = new List<float>();
            Material nightSky = null; Transform nightDome = null; List<Lamp> lamps = null;
            Material foamMat = null; Material sandMat = null; SeaTint seaTint = null; Mesh seaMesh = null; Vector3[] seaBase = null; Color[] seaCol = null;
            Light radioLight = null, gemLight = null, gemFill = null, charFill = null; Material radioScreen = null, beamMat = null; Transform beam = null;

            s.setup = d =>
            {
                // barcos de pesca ao largo (formas simples, no mesmo estilo do jogo)
                var cols = new[] { new Color(0.85f, 0.26f, 0.22f), new Color(0.95f, 0.76f, 0.3f), new Color(0.25f, 0.55f, 0.85f), new Color(0.9f, 0.4f, 0.6f), new Color(0.95f, 0.76f, 0.3f) };
                var pos = new[] { new Vector3(-104f, SeaY, -34f), new Vector3(-122f, SeaY, 22f), new Vector3(-146f, SeaY, -8f), new Vector3(-96f, SeaY, 46f), new Vector3(-170f, SeaY, 34f) };
                for (int i = 0; i < pos.Length; i++)
                {
                    var b = MakeBoat(cols[i], i); b.position = pos[i]; b.rotation = Quaternion.Euler(0f, 70f + i * 35f, 0f);
                    d.Props.Add(b.gameObject); boats.Add(b); boatBase.Add(pos[i]);
                }

                nightSky = BuildNightSky(d, out nightDome);
                BuildWallSteps(d);
                lamps = BuildLamps(d);
                if (RenderSettings.skybox != null && RenderSettings.skybox.HasProperty("_SunSizeConvergence")) RenderSettings.skybox.SetFloat("_SunSizeConvergence", 10f); // sol mais definido, menos clarão
                sandMat = BuildSandbar(d, out foamMat);
                BuildBotes(d, botes, boteBase, boteYaw);
                // mar com ondas (material toon do próprio jogo, cor de vértice para as cristas)
                var seaGo = CreateSea(out seaMesh, out seaBase);
                d.Props.Add(seaGo); seaTint = seaGo.GetComponent<SeaTint>();

                // rádio na mão do Lince
                var lince = d.Script.actors[1];
                var anim = lince.root != null ? lince.root.GetComponentInChildren<Animator>() : null;
                Transform hand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.LeftHand) : null;
                var radio = new GameObject("Radio").transform;
                if (anim != null && anim.isHuman) radio.gameObject.AddComponent<RadioGrip>().anim = anim; // encaixado na mão esquerda em LateUpdate
                else { radio.SetParent(lince.root, false); radio.localPosition = new Vector3(0.2f, 1.25f, 0.3f); }
                var radioPrefab = Resources.Load<GameObject>("Cutscenes/Radio");
                if (radioPrefab != null)
                {
                    var rm = Object.Instantiate(radioPrefab, radio, false);
                    rm.transform.localPosition = Vector3.zero; rm.transform.localRotation = Quaternion.identity; rm.transform.localScale = Vector3.one;
                    var rmf = rm.GetComponentInChildren<MeshFilter>(); if (rmf != null && rmf.transform != rm.transform) rm.transform.localRotation = Quaternion.Inverse(rmf.transform.localRotation); // eixos do Blender: +Y altura, ecrã em -Z
                    radioScreen = Lit(new Color(0.45f, 0.95f, 1f), new Color(0.35f, 0.95f, 1f) * 1.6f);
                    foreach (var rr in rm.GetComponentsInChildren<Renderer>())
                    {
                        var ms = rr.sharedMaterials;
                        for (int k = 0; k < ms.Length; k++)
                        {
                            string n = ms[k] != null ? ms[k].name : "";
                            ms[k] = n.Contains("Screen") ? radioScreen
                                  : n.Contains("Accent") ? Lit(new Color(1f, 0.6f, 0.2f), new Color(1f, 0.5f, 0.1f) * 0.6f)
                                  : n.Contains("Dark") ? Lit(new Color(0.06f, 0.06f, 0.1f), null)
                                  : Lit(new Color(0.16f, 0.17f, 0.3f), null);
                        }
                        rr.sharedMaterials = ms;
                        rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                }
                else
                {
                    var body = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(body.GetComponent<Collider>());
                    body.transform.SetParent(radio, false); body.transform.localScale = new Vector3(0.13f, 0.085f, 0.035f);
                    body.GetComponent<Renderer>().material = Lit(new Color(0.12f, 0.12f, 0.2f), null);
                    radioScreen = Lit(new Color(0.45f, 0.95f, 1f), new Color(0.35f, 0.95f, 1f) * 1.6f);
                }
                if (lince.root != null) foreach (var lr in lince.root.GetComponentsInChildren<Renderer>(true)) if (lr.name.Contains("Rifle")) lr.enabled = false; // mão livre para o rádio
                var rl = new GameObject("RadioLight"); rl.transform.SetParent(radio, false); rl.transform.localPosition = new Vector3(0f, 0f, -0.15f);
                radioLight = rl.AddComponent<Light>(); radioLight.type = LightType.Point; radioLight.color = new Color(0.45f, 0.92f, 1f); radioLight.range = 3.2f; radioLight.intensity = 0f;
                d.Props.Add(radio.gameObject);

                // atuação: gestos por cima do Animator (espaço do personagem)
                var A = CutsceneActing.Axis.Right; var U = CutsceneActing.Axis.Up;
                var riotAct = d.Script.actors[0].root != null ? CutsceneActing.Attach(d.Script.actors[0].root) : null;
                if (riotAct != null)
                {
                    riotAct.Add(HumanBodyBones.Head, U, 15.6f, 20f, -38f, 0f, 1f, 0.5f);                 // olha para a Lince
                    riotAct.Add(HumanBodyBones.Head, A, 16.2f, 19.6f, -7f, 4f, 1.4f, 0.4f);              // ri-se, cabeça atrás
                    riotAct.Add(HumanBodyBones.Spine, A, 16.5f, 19.4f, 0f, 2.2f, 2.8f, 0.4f);            // tronco a abanar
                    riotAct.Add(HumanBodyBones.Head, U, 21.2f, 24.9f, 55f, 0f, 1f, 0.5f);                // olha por cima do ombro: "acompanha, querida"
                    riotAct.Add(HumanBodyBones.Head, A, 21.4f, 24.8f, -4f, 3f, 1.1f, 0.4f);
                    riotAct.Add(HumanBodyBones.Spine, U, 21.2f, 24.9f, 12f, 0f, 1f, 0.5f);
                    riotAct.Add(HumanBodyBones.Head, A, 41f, 46.6f, 5f, 4f, 0.9f, 0.5f);                 // afirma com a cabeça
                    riotAct.Add(HumanBodyBones.Head, U, 46.8f, 50f, 22f, 0f, 1f, 0.6f);                  // ouve a Lince
                    riotAct.Clip("Riot@C1_Idle", -0.6f, 16.2f).Clip("Riot@C1_Laugh", 15.6f, 18.9f, 0.5f).Clip("Riot@C1_Idle", 18.3f, 20.2f)
                           .Clip("Riot@C1_Idle", 29.8f, 41.4f, 0.7f).Clip("Riot@C1_Talk", 40.8f, 47.0f).Clip("Riot@C1_Idle", 46.4f, 70f);
                }
                // mãos livres na cutscene: desliga o IK das armas e esconde-as (os clips do Blender mandam nos braços)
                foreach (var act in d.Script.actors)
                {
                    if (act.root == null) continue;
                    var hd = act.root.GetComponentInChildren<ModelWeaponHolder>(true);
                    if (hd == null) continue;
                    hd.enabled = false;
                    foreach (var fn in new[] { "m_WeaponR", "m_WeaponL" })
                    {
                        var fi = typeof(ModelWeaponHolder).GetField(fn, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                        var w = fi != null ? fi.GetValue(hd) as Transform : null;
                        if (w != null) w.gameObject.SetActive(false);
                    }
                }
                if (riotAct != null) { riotAct.walkArmsClip = "Riot@C1_WalkArms"; riotAct.walkArmsPhase = 0.5f; riotAct.walkAnimSpeed = 0.8f; }
                var linceAct = d.Script.actors[1].root != null ? CutsceneActing.Attach(d.Script.actors[1].root) : null;
                if (linceAct != null)
                {
                    linceAct.Add(HumanBodyBones.Head, U, 11.8f, 16f, 28f, 0f, 1f, 0.5f);                 // avisa a Riot
                    linceAct.Add(HumanBodyBones.Head, A, 25f, 29.5f, 12f, 0f, 1f, 0.5f);                 // olha o rádio a andar
                    linceAct.Add(HumanBodyBones.Neck, A, 30.2f, 38.5f, 14f, 3f, 0.5f, 0.8f);             // escuta o rádio
                    linceAct.Add(HumanBodyBones.Head, U, 41f, 50f, 18f, 0f, 1f, 0.8f);                   // olha a Riot
                    linceAct.Add(HumanBodyBones.Head, A, 60.5f, 64.8f, -7f, 3f, 0.4f, 0.7f);             // olha a Gem: "Too easy."
                    linceAct.Clip("Lince@C1_Idle", -0.6f, 12.6f).Clip("Lince@C1_Talk", 11.8f, 16.4f).Clip("Lince@C1_Idle", 15.8f, 21.0f)
                            .Clip("Lince@C1_Radio", 29.7f, 41.4f, 0.8f).Clip("Lince@C1_Idle", 40.6f, 70f);
                    linceAct.Add(HumanBodyBones.Head, U, 47.2f, 49.6f, 0f, 7f, 1.1f, 0.4f);              // abana a cabeça: "or nobody who came back"
                    linceAct.Add(HumanBodyBones.Head, A, 64.6f, 69.5f, -9f, 0f, 1f, 0.4f);               // olha para o feixe
                    if (riotAct != null) riotAct.Add(HumanBodyBones.Head, A, 63.5f, 69.5f, -10f, 0f, 1f, 0.8f);
                }

                if (linceAct != null) { linceAct.walkArmsClip = "Lince@C1_WalkArms"; linceAct.walkArmsPhase = 0.5f; linceAct.walkAnimSpeed = 0.85f; }

                // luz de enchimento das personagens: acompanha a câmara, para as caras não ficarem em contraluz
                var cf = new GameObject("CharFill"); charFill = cf.AddComponent<Light>(); charFill.type = LightType.Spot; charFill.spotAngle = 60f; charFill.range = 14f; charFill.shadows = LightShadows.None; charFill.intensity = 0f;
                d.Props.Add(cf);

                // luz dourada da Gem + feixe
                var gl = new GameObject("GemLight"); gl.transform.position = GemTop;
                gemLight = gl.AddComponent<Light>(); gemLight.type = LightType.Point; gemLight.color = new Color(1f, 0.78f, 0.35f); gemLight.range = 38f; gemLight.intensity = 0f;
                d.Props.Add(gl);
                var gf = new GameObject("GemFill"); gf.transform.position = LinceStop + new Vector3(2.4f, 0.9f, -0.4f);
                gemFill = gf.AddComponent<Light>(); gemFill.type = LightType.Point; gemFill.color = new Color(1f, 0.76f, 0.38f); gemFill.range = 7f; gemFill.intensity = 0f;
                d.Props.Add(gf);

                var bm = GameObject.CreatePrimitive(PrimitiveType.Quad); Object.Destroy(bm.GetComponent<Collider>());
                bm.name = "GemBeam"; bm.transform.position = GemTop + Vector3.up * 40f; bm.transform.localScale = new Vector3(9f, 80f, 1f);
                beamMat = BeamMaterial(); bm.GetComponent<Renderer>().material = beamMat;
                bm.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                beam = bm.transform; d.Props.Add(bm);
            };

            s.tick = (d, t) =>
            {
                float nightK = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(36f, 54f, t)); s_SeaNight = nightK; s_SeaGlit = Mathf.Clamp01(Mathf.InverseLerp(44f, 30f, t)); if (d.Cam != null) s_SeaCam = d.Cam.transform.position;
                if (seaMesh != null) AnimateSea(seaMesh, seaBase, ref seaCol, t);
                if (lamps != null) foreach (var lp in lamps) lp.Tick(t);
                if (sandMat != null && sandMat.HasProperty("_Color")) sandMat.color = Color.Lerp(new Color(0.88f, 0.70f, 0.62f), new Color(0.20f, 0.22f, 0.40f), nightK);
                if (foamMat != null) foamMat.color = new Color(1f, 1f, 1f, Mathf.Lerp(0.8f, 0.35f, nightK) * (0.8f + 0.2f * Mathf.Sin(t * 1.3f)));
                if (seaTint != null) seaTint.Apply(Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(36f, 54f, t)));
                for (int i = 0; i < botes.Count; i++)
                {
                    if (botes[i] == null) continue;
                    float w = t * 0.9f + i * 2.3f;
                    botes[i].position = boteBase[i] + new Vector3(0f, Mathf.Sin(w) * 0.10f, 0f);
                    botes[i].rotation = Quaternion.Euler(Mathf.Sin(w * 0.8f) * 2.5f, boteYaw[i], Mathf.Sin(w * 1.1f) * 3.2f);
                }
                for (int i = 0; i < boats.Count; i++)
                {
                    if (boats[i] == null) continue;
                    float w = t * 0.8f + i * 1.7f;
                    boats[i].position = boatBase[i] + new Vector3(0f, Mathf.Sin(w) * 0.12f, 0f);
                    boats[i].rotation = Quaternion.Euler(Mathf.Sin(w * 0.9f) * 2.2f, 70f + i * 35f + t * 0.4f, Mathf.Sin(w * 1.1f) * 3f);
                }
                if (nightDome != null && d.Cam != null) nightDome.position = d.Cam.transform.position;
                if (nightSky != null) nightSky.color = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(43f, 53f, t)));
                if (charFill != null && d.Cam != null)
                {
                    var ct = d.Cam.transform;
                    charFill.transform.position = ct.position + ct.right * 1.1f + ct.up * 0.6f - ct.forward * 0.3f;
                    charFill.transform.rotation = Quaternion.LookRotation(ct.forward * 4f - ct.right * 1.1f - ct.up * 0.6f);
                    charFill.color = Color.Lerp(new Color(0.98f, 0.9f, 0.82f), new Color(0.66f, 0.76f, 1f), nightK);
                    if (t >= 40f && t < 46.8f) charFill.color = new Color(0.8f, 0.92f, 1f); // a pele da Riot satura com luz quente: enchimento frio
                    charFill.intensity = t < 20f ? 0f : t < 30f ? 1.5f : t < 40f ? 1.6f : t < 46.8f ? 1.0f : t < 50f ? 1.5f : t < 60f ? 0f : 0.7f;
                }
                // rádio acende em S4 e fica fraco depois
                if (radioLight != null) radioLight.intensity = t < 30f ? 0f : (t < 40f ? 1.5f + Mathf.PerlinNoise(t * 9f, 0.3f) * 0.9f : Mathf.Lerp(1.5f, 0.15f, Mathf.Clamp01((t - 40f) / 2f)));
                if (radioScreen != null) radioScreen.SetColor("_EmissionColor", new Color(0.35f, 0.95f, 1f) * (t < 30f ? 0.2f : 1.2f + Mathf.PerlinNoise(t * 12f, 2f) * 0.9f));
                // Gem: sobe a luz com a noite; pulsa
                float night = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(40f, 54f, t));
                float pulse = 0.9f + 0.1f * Mathf.Sin(t * 2.2f);
                if (gemLight != null) gemLight.intensity = Mathf.Lerp(0.1f, 3.4f, night) * pulse;
                if (gemFill != null) gemFill.intensity = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(58f, 61f, t)) * 1.7f;
                if (beamMat != null) beamMat.SetColor("_TintColor", new Color(1f, 0.78f, 0.35f, Mathf.Lerp(0.02f, 0.5f, night) * pulse));
                if (beam != null && d.Cam != null) { var bd = beam.position - d.Cam.transform.position; bd.y = 0f; if (bd.sqrMagnitude > 0.01f) beam.rotation = Quaternion.LookRotation(bd); } // feixe sempre de frente para a câmara
            };

            return s;
        }

        // O passeio marginal fica atrás de um muro baixo: a dupla sobe e desce uns degraus de pedra (props abaixo).
        static readonly Vector2[] WallSteps = { new Vector2(-47.8f, -0.1f), new Vector2(-46.9f, 0.15f), new Vector2(-45.9f, 0.4f), new Vector2(-44.9f, 0.55f),
                                                new Vector2(-44.0f, 0.55f), new Vector2(-43.2f, 0.3f), new Vector2(-42.3f, 0.05f), new Vector2(-41.6f, -0.1f) };

        static Key[] Cat(Key[] a, Key[] b, Key[] c)
        {
            var l = new List<Key>(a); l.AddRange(b); l.AddRange(c); return l.ToArray();
        }

        static float GroundY(float x)
        {
            if (x <= WallSteps[0].x || x >= WallSteps[WallSteps.Length - 1].x) return BeachY;
            for (int i = 0; i < WallSteps.Length - 1; i++)
                if (x <= WallSteps[i + 1].x) return Mathf.Lerp(WallSteps[i].y, WallSteps[i + 1].y, Mathf.InverseLerp(WallSteps[i].x, WallSteps[i + 1].x, x));
            return BeachY;
        }

        /// <summary>Percurso a pé de a até b a velocidade constante, com a altura do chão (degraus do muro) amostrada pelo caminho.</summary>
        static Key[] Route(Vector3 a, Vector3 b, float t0, float t1, float yawEnd)
        {
            int n = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(b.x - a.x) / 0.4f));
            var l = new List<Key>();
            for (int i = 0; i <= n; i++)
            {
                float u = i / (float)n, x = Mathf.Lerp(a.x, b.x, u);
                l.Add(new Key { t = Mathf.Lerp(t0, t1, u), pos = new Vector3(x, i == n ? b.y : GroundY(x), Mathf.Lerp(a.z, b.z, u)), yaw = i == n ? yawEnd : 90f });
            }
            return l.ToArray();
        }

        static Key[] WallCrossing(Vector3 a, Vector3 b, float t0, float t1, float yawA, float yawB)
        {
            var l = new List<Key> { new Key { t = t0, pos = a, yaw = yawA } };
            foreach (var st in WallSteps)
            {
                float u = Mathf.InverseLerp(a.x, b.x, st.x);
                l.Add(new Key { t = Mathf.Lerp(t0, t1, u), pos = new Vector3(st.x, st.y, Mathf.Lerp(a.z, b.z, u)), yaw = 90f });
            }
            l.Add(new Key { t = t1, pos = b, yaw = yawB });
            return l.ToArray();
        }

        // ------------------------------------------------------------------ banco de areia
        // A praia original desce abaixo do nível do mar a oeste de x≈-54: banco de areia modelado em código
        // (dunas suaves, areia húmida, rebordo de espuma, conchas, troncos, tufos de erva e dois botes encalhados).
        const float SbCx = -57f, SbCz = 3.5f, SbRx = 17f, SbRz = 12.5f;

        static float SandHeight(float x, float z)
        {
            float dx = (x - SbCx) / SbRx, dz = (z - SbCz) / SbRz;
            float ang = Mathf.Atan2(dz, dx);
            float wob = 1f + 0.10f * (Mathf.PerlinNoise(Mathf.Cos(ang) * 1.6f + 5f, Mathf.Sin(ang) * 1.6f + 5f) - 0.5f) * 2f;
            float r = Mathf.Sqrt(dx * dx + dz * dz) / wob;
            float dune = (Mathf.PerlinNoise(x * 0.35f, z * 0.35f) - 0.5f) * 0.07f + (Mathf.PerlinNoise(x * 1.3f + 9f, z * 1.3f) - 0.5f) * 0.02f;
            float top = -0.12f + dune;
            return Mathf.Lerp(top, -1.6f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.62f, 1f, r)));
        }

        static Material BuildSandbar(CutsceneDirector d, out Material foamMat)
        {
            Material src = null;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include)) if (r.name == "BG_Mar") { src = r.sharedMaterial; break; }
            const int NX = 96, NZ = 76;
            float x0 = SbCx - SbRx * 1.25f, z0 = SbCz - SbRz * 1.25f, dx = SbRx * 2.5f / NX, dz = SbRz * 2.5f / NZ;
            var v = new Vector3[(NX + 1) * (NZ + 1)]; var col = new Color[v.Length]; var tri = new int[NX * NZ * 6];
            var dry = new Color(1f, 0.86f, 0.62f); var wet = new Color(0.66f, 0.52f, 0.38f); var shallow = new Color(0.55f, 0.78f, 0.82f);
            for (int z = 0; z <= NZ; z++) for (int x = 0; x <= NX; x++)
            {
                float px = x0 + x * dx, pz = z0 + z * dz, h = SandHeight(px, pz); int k = z * (NX + 1) + x;
                v[k] = new Vector3(px, h, pz);
                col[k] = h > -0.45f ? Color.Lerp(dry, wet, Mathf.InverseLerp(-0.2f, -0.45f, h)) : Color.Lerp(wet, shallow, Mathf.InverseLerp(-0.45f, -1.05f, h));
                // salpicos de areia mais escura (matiz)
                float n = Mathf.PerlinNoise(px * 2.1f, pz * 2.1f); col[k] *= Mathf.Lerp(0.93f, 1.04f, n);
            }
            int t = 0;
            for (int z = 0; z < NZ; z++) for (int x = 0; x < NX; x++)
            {
                int a = z * (NX + 1) + x, b = a + 1, c = a + NX + 1, e = c + 1;
                tri[t++] = a; tri[t++] = c; tri[t++] = b; tri[t++] = b; tri[t++] = c; tri[t++] = e;
            }
            var mesh = new Mesh { name = "CutsceneSandbar", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = v; mesh.triangles = tri; mesh.colors = col; mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var go = new GameObject("CutsceneSandbar"); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            var m = src != null ? new Material(src) : new Material(Shader.Find("Standard"));
            if (m.HasProperty("_VertexColor")) m.SetFloat("_VertexColor", 1f);
            if (m.HasProperty("_Color")) m.color = Color.white;
            if (m.HasProperty("_Emission")) m.SetColor("_Emission", Color.black);
            mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            d.Props.Add(go);

            // espuma na linha de água
            var foam = new GameObject("CutsceneFoam");
            var fm = new Mesh { name = "Foam" };
            const int A = 120; var fv = new Vector3[A * 2]; var fc = new Color[A * 2]; var ft = new int[A * 6];
            for (int i = 0; i < A; i++)
            {
                float ang = i / (float)A * Mathf.PI * 2f; float cx = Mathf.Cos(ang), sz = Mathf.Sin(ang);
                float lo = 0.2f, hi = 1.4f; for (int it = 0; it < 22; it++) { float mid = (lo + hi) * 0.5f; if (SandHeight(SbCx + cx * SbRx * mid, SbCz + sz * SbRz * mid) > -0.85f) lo = mid; else hi = mid; }
                float rr = lo; float w = 0.55f + 0.5f * Mathf.PerlinNoise(i * 0.31f, 3f);
                fv[i * 2] = new Vector3(SbCx + cx * SbRx * (rr - 0.015f), -0.74f, SbCz + sz * SbRz * (rr - 0.015f));
                fv[i * 2 + 1] = new Vector3(SbCx + cx * (SbRx * rr + w * 1.8f), -0.74f, SbCz + sz * (SbRz * rr + w * 1.8f));
                fc[i * 2] = new Color(1f, 1f, 1f, 0.75f); fc[i * 2 + 1] = new Color(1f, 1f, 1f, 0f);
                int n2 = (i + 1) % A, q = i * 6;
                ft[q] = i * 2; ft[q + 1] = i * 2 + 1; ft[q + 2] = n2 * 2; ft[q + 3] = n2 * 2; ft[q + 4] = i * 2 + 1; ft[q + 5] = n2 * 2 + 1;
            }
            fm.vertices = fv; fm.colors = fc; fm.triangles = ft; fm.RecalculateBounds();
            foam.AddComponent<MeshFilter>().sharedMesh = fm;
            var fr = foam.AddComponent<MeshRenderer>();
            foamMat = new Material(Shader.Find("Sprites/Default")); fr.sharedMaterial = foamMat; fr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            d.Props.Add(foam);

            // detalhes: conchas, seixos, tronco, tufos de erva
            var rng = new System.Random(11);
            for (int i = 0; i < 26; i++)
            {
                float px = SbCx + (float)(rng.NextDouble() * 2 - 1) * SbRx * 0.6f, pz = SbCz + (float)(rng.NextDouble() * 2 - 1) * SbRz * 0.6f;
                float h = SandHeight(px, pz); if (h < -0.4f) continue;
                bool shell = i % 3 != 0;
                var g = GameObject.CreatePrimitive(PrimitiveType.Sphere); Object.Destroy(g.GetComponent<Collider>()); g.name = "CutsceneDetail";
                float sz2 = shell ? 0.06f + 0.05f * (float)rng.NextDouble() : 0.10f + 0.10f * (float)rng.NextDouble();
                g.transform.position = new Vector3(px, h + sz2 * 0.15f, pz); g.transform.localScale = new Vector3(sz2, sz2 * 0.5f, sz2 * 0.8f);
                g.transform.rotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                g.GetComponent<Renderer>().material = Lit(shell ? new Color(0.98f, 0.9f, 0.86f) : new Color(0.45f, 0.42f, 0.42f), null);
                g.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; d.Props.Add(g);
            }
            for (int i = 0; i < 3; i++)
            {
                float px = SbCx + 6f + i * 3.5f - 8f, pz = SbCz - 6.5f + i * 1.4f; float h = SandHeight(px, pz);
                var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(g.GetComponent<Collider>()); g.name = "CutsceneDriftwood";
                g.transform.position = new Vector3(px, h + 0.08f, pz); g.transform.localScale = new Vector3(0.14f, 0.9f + 0.4f * i, 0.14f);
                g.transform.rotation = Quaternion.Euler(90f, 30f + i * 55f, 82f);
                g.GetComponent<Renderer>().material = Lit(new Color(0.46f, 0.36f, 0.28f), null); d.Props.Add(g);
            }
            for (int i = 0; i < 6; i++)
            {
                float px = SbCx + 3f + (float)rng.NextDouble() * 9f, pz = SbCz + 4.5f + (float)rng.NextDouble() * 5f; float h = SandHeight(px, pz); if (h < -0.3f) continue;
                for (int bl = 0; bl < 7; bl++)
                {
                    var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Object.Destroy(g.GetComponent<Collider>()); g.name = "CutsceneGrass";
                    g.transform.position = new Vector3(px + (float)(rng.NextDouble() - .5) * 0.3f, h + 0.28f, pz + (float)(rng.NextDouble() - .5) * 0.3f);
                    g.transform.localScale = new Vector3(0.025f, 0.28f + 0.1f * (float)rng.NextDouble(), 0.025f);
                    g.transform.rotation = Quaternion.Euler((float)(rng.NextDouble() - .5) * 40f, 0f, (float)(rng.NextDouble() - .5) * 40f);
                    g.GetComponent<Renderer>().material = Lit(new Color(0.42f, 0.62f, 0.25f), null); d.Props.Add(g);
                }
            }
            return m;
        }

        // ------------------------------------------------------------------ céu noturno
        // Cúpula com gradiente azul-noite e estrelas, que aparece por cima do céu do jogo quando anoitece.
        static Material BuildNightSky(CutsceneDirector d, out Transform dome)
        {
            const float R = 1150f; const int LON = 32, LAT = 16;
            var v = new List<Vector3>(); var c = new List<Color>(); var tri = new List<int>();
            var zenith = new Color(0.035f, 0.055f, 0.16f); var horizon = new Color(0.20f, 0.24f, 0.50f); var glow = new Color(0.42f, 0.34f, 0.52f);
            for (int la = 0; la <= LAT; la++)
            {
                float e = Mathf.Lerp(-0.35f, Mathf.PI * 0.5f, la / (float)LAT), y = Mathf.Sin(e), r = Mathf.Cos(e);
                for (int lo = 0; lo <= LON; lo++)
                {
                    float a = lo / (float)LON * Mathf.PI * 2f;
                    var dir = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                    v.Add(dir * R);
                    var col = Color.Lerp(horizon, zenith, Mathf.Pow(Mathf.Clamp01(y / 0.75f), 0.6f));
                    // resto do pôr do sol a oeste (-X), junto ao horizonte
                    col = Color.Lerp(col, glow, Mathf.Clamp01(-dir.x) * Mathf.Clamp01(1f - Mathf.Abs(y) / 0.22f) * 0.8f);
                    c.Add(col);
                }
            }
            for (int la = 0; la < LAT; la++) for (int lo = 0; lo < LON; lo++)
            {
                int a = la * (LON + 1) + lo, b = a + 1, e2 = a + LON + 1, f = e2 + 1;
                tri.Add(a); tri.Add(e2); tri.Add(b); tri.Add(b); tri.Add(e2); tri.Add(f);
            }
            // estrelas
            var rng = new System.Random(7);
            for (int i = 0; i < 260; i++)
            {
                float y = 0.06f + (float)rng.NextDouble() * 0.94f, a = (float)rng.NextDouble() * Mathf.PI * 2f, r = Mathf.Sqrt(1f - y * y);
                var dir = new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r);
                var right = Vector3.Cross(Vector3.up, dir).normalized; var up = Vector3.Cross(dir, right);
                float sz = (1.6f + 2.6f * (float)rng.NextDouble() * (float)rng.NextDouble()) * (R - 20f) / 1000f;
                var col = new Color(1f, 0.96f, 0.9f, 0.35f + 0.65f * (float)rng.NextDouble()); var p0 = dir * (R - 20f); int n = v.Count;
                v.Add(p0 + up * sz); v.Add(p0 + right * sz); v.Add(p0 - up * sz); v.Add(p0 - right * sz);
                for (int k = 0; k < 4; k++) c.Add(col);
                tri.Add(n); tri.Add(n + 1); tri.Add(n + 2); tri.Add(n); tri.Add(n + 2); tri.Add(n + 3);
            }
            var mesh = new Mesh { name = "NightSky", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetColors(c); mesh.SetTriangles(tri, 0); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * R * 2.2f);
            var go = new GameObject("CutsceneNightSky"); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); var m = new Material(Shader.Find("Sprites/Default")) { renderQueue = 2501 };
            m.color = new Color(1f, 1f, 1f, 0f); mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            d.Props.Add(go); dome = go.transform;
            return m;
        }

        // ------------------------------------------------------------------ botes
        // Os botes do cenário (BG_Bote_*) são caixas; durante a cutscene escondem-se e entram botes modelados no Blender.
        public class BoteRestore : MonoBehaviour
        {
            public List<Renderer> hidden = new List<Renderer>();
            void OnDestroy() { foreach (var r in hidden) if (r != null) r.enabled = true; }
        }

        static Transform MakeBote(Color hull, string tag)
        {
            var prefab = Resources.Load<GameObject>("Cutscenes/Bote");
            if (prefab == null) return null;
            var root = new GameObject("Bote_" + tag).transform;
            var m = Object.Instantiate(prefab, root, false); m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity; m.transform.localScale = Vector3.one;
            foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                for (int k = 0; k < ms.Length; k++)
                {
                    string n = ms[k] != null ? ms[k].name : "";
                    ms[k] = n.Contains("Hull") ? Lit(hull, null)
                          : n.Contains("Stripe") ? Lit(new Color(0.97f, 0.94f, 0.86f), null)
                          : n.Contains("Deck") ? Lit(new Color(0.78f, 0.6f, 0.4f), null)
                          : n.Contains("Sail") ? Lit(new Color(0.88f, 0.8f, 0.62f), null)
                          : n.Contains("Accent") ? Lit(new Color(1f, 0.62f, 0.2f), new Color(0.9f, 0.45f, 0.1f) * 0.35f)
                          : n.Contains("Glass") ? Lit(new Color(0.75f, 0.9f, 0.95f), new Color(0.5f, 0.4f, 0.2f) * 0.5f)
                          : Lit(new Color(0.12f, 0.1f, 0.13f), null);
                }
                r.sharedMaterials = ms; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return root;
        }

        static void BuildBotes(CutsceneDirector d, List<Transform> bobbers, List<Vector3> bobBase, List<float> bobYaw)
        {
            var hullCols = new[] { new Color(0.12f, 0.62f, 0.78f), new Color(0.92f, 0.38f, 0.30f), new Color(0.96f, 0.76f, 0.22f), new Color(0.30f, 0.62f, 0.40f) };
            var restore = new GameObject("BoteRestore").AddComponent<BoteRestore>(); d.Props.Add(restore.gameObject);
            int idx = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include))
            {
                if (!r.name.StartsWith("BG_Bote")) continue;
                var b = MakeBote(hullCols[idx % hullCols.Length], r.name); if (b == null) continue;
                var pos = r.bounds.center; pos.y = -1.28f;
                b.position = pos; b.rotation = Quaternion.Euler(0f, r.transform.eulerAngles.y + (idx % 2 == 0 ? 0f : 180f), 0f);
                restore.hidden.Add(r); r.enabled = false;
                d.Props.Add(b.gameObject); bobbers.Add(b); bobBase.Add(pos); bobYaw.Add(b.eulerAngles.y); idx++;
            }
            // dois botes encalhados no banco de areia
            var beach = new[] { new Vector3(-54.5f, 0f, -2.8f), new Vector3(-61f, 0f, 10.5f) };
            var beachYaw = new[] { 35f, -70f };
            for (int i = 0; i < 2; i++)
            {
                var b = MakeBote(hullCols[(i + 2) % hullCols.Length], "Beached" + i); if (b == null) continue;
                float h = SandHeight(beach[i].x, beach[i].z);
                b.position = new Vector3(beach[i].x, h - 0.14f, beach[i].z); b.rotation = Quaternion.Euler(0f, beachYaw[i], 2.5f);
                d.Props.Add(b.gameObject);
            }
        }

        // ------------------------------------------------------------------ candeeiros do passeio
        /// <summary>Candeeiro de rua: acende (a tremer) ao cair da noite; dá luz quente e pontos de brilho ao fundo.</summary>
        public class Lamp
        {
            public Material bulb; public Light light; public float tOn, power;
            public void Tick(float t)
            {
                float k = Mathf.Clamp01((t - tOn) / 1.4f);
                float flick = k <= 0f ? 0f : k < 1f ? (Mathf.PerlinNoise(t * 23f, tOn) > 0.45f ? k : k * 0.15f) : 1f;
                if (bulb != null) bulb.SetColor("_EmissionColor", new Color(1f, 0.74f, 0.42f) * (0.05f + 2.6f * flick));
                if (light != null) light.intensity = power * flick;
            }
        }

        public class PixelLightRestore : MonoBehaviour { public int count; void OnDestroy() { QualitySettings.pixelLightCount = count; } }

        static List<Lamp> BuildLamps(CutsceneDirector d)
        {
            var keep = new GameObject("PixelLightRestore").AddComponent<PixelLightRestore>(); keep.count = QualitySettings.pixelLightCount; d.Props.Add(keep.gameObject);
            QualitySettings.pixelLightCount = Mathf.Max(keep.count, 8);
            var list = new List<Lamp>();
            // x, z, luz real (0/1)
            var spots = new[] { new Vector3(-43.25f, 0.6f, 1f), new Vector3(-43.25f, 10.6f, 1f), new Vector3(-35.0f, 11.2f, 1f), new Vector3(-43.25f, -9.5f, 0f), new Vector3(-43.25f, 20.5f, 0f), new Vector3(-43.25f, -19.5f, 0f), new Vector3(-43.25f, 30.5f, 0f) };
            var dark = Lit(new Color(0.07f, 0.08f, 0.1f), null);
            for (int i = 0; i < spots.Length; i++)
            {
                var root = new GameObject("CutsceneLamp").transform; root.position = new Vector3(spots[i].x, BeachY, spots[i].y); root.localScale = Vector3.one * 0.82f; d.Props.Add(root.gameObject);
                Piece(root, PrimitiveType.Cylinder, new Vector3(0f, 0.12f, 0f), new Vector3(0.22f, 0.12f, 0.22f), dark);   // base
                Piece(root, PrimitiveType.Cylinder, new Vector3(0f, 1.25f, 0f), new Vector3(0.07f, 1.25f, 0.07f), dark);   // poste
                Piece(root, PrimitiveType.Cube, new Vector3(0f, 2.52f, 0f), new Vector3(0.3f, 0.04f, 0.3f), dark);         // prato
                Piece(root, PrimitiveType.Cube, new Vector3(0f, 2.96f, 0f), new Vector3(0.34f, 0.05f, 0.34f), dark);       // tampa
                Piece(root, PrimitiveType.Sphere, new Vector3(0f, 3.03f, 0f), new Vector3(0.1f, 0.1f, 0.1f), dark);
                var lamp = new Lamp { tOn = 37.2f + i * 0.55f, power = 1.0f };
                lamp.bulb = Lit(new Color(1f, 0.9f, 0.7f), new Color(1f, 0.74f, 0.42f) * 0.05f);
                Piece(root, PrimitiveType.Cube, new Vector3(0f, 2.74f, 0f), new Vector3(0.22f, 0.38f, 0.22f), lamp.bulb);  // lanterna
                if (spots[i].z > 0.5f)
                {
                    var lg = new GameObject("LampLight"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(0f, 2.6f, 0f);
                    lamp.light = lg.AddComponent<Light>(); lamp.light.type = LightType.Point; lamp.light.color = new Color(1f, 0.8f, 0.6f); lamp.light.range = 8f; lamp.light.intensity = 0f; lamp.light.shadows = LightShadows.None;
                }
                list.Add(lamp);
            }
            return list;
        }

        static void Piece(Transform parent, PrimitiveType type, Vector3 p, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(type); Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = p; g.transform.localScale = scale;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        static void BuildWallSteps(CutsceneDirector d)
        {
            var tops = new[] { new Vector2(-46.9f, 0.15f), new Vector2(-45.9f, 0.4f), new Vector2(-44.9f, 0.55f), new Vector2(-43.2f, 0.3f), new Vector2(-42.3f, 0.05f) };
            foreach (var t in tops)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.Destroy(g.GetComponent<Collider>());
                g.name = "CutsceneStep";
                g.transform.position = new Vector3(t.x, (t.y - 0.3f) * 0.5f, 4.6f);
                g.transform.localScale = new Vector3(0.9f, t.y + 0.3f, 6.5f);
                g.GetComponent<Renderer>().material = Lit(new Color(0.8f, 0.55f, 0.48f), null);
                d.Props.Add(g);
            }
        }

        // ------------------------------------------------------------------ mar
        const int SeaNX = 118, SeaNZ = 96;
        const float SeaCell = 3.4f, SeaX0 = -52f, SeaZ0 = -160f, SeaH = -1.12f;

        static GameObject CreateSea(out Mesh mesh, out Vector3[] baseV)
        {
            var go = new GameObject("SeaWaves");
            mesh = new Mesh { name = "SeaWaves", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            var v = new Vector3[(SeaNX + 1) * (SeaNZ + 1)];
            var tri = new int[SeaNX * SeaNZ * 6];
            for (int z = 0; z <= SeaNZ; z++) for (int x = 0; x <= SeaNX; x++) v[z * (SeaNX + 1) + x] = new Vector3(SeaX0 - x * SeaCell, SeaH, SeaZ0 + z * SeaCell);
            int t = 0;
            for (int z = 0; z < SeaNZ; z++) for (int x = 0; x < SeaNX; x++)
            {
                int a = z * (SeaNX + 1) + x, b = a + 1, c = a + SeaNX + 1, d = c + 1;
                tri[t++] = a; tri[t++] = b; tri[t++] = c; tri[t++] = b; tri[t++] = d; tri[t++] = c;
            }
            mesh.vertices = v; mesh.triangles = tri; mesh.colors = new Color[v.Length];
            baseV = (Vector3[])v.Clone();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            Material src = null;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (r.name == "BG_Mar") { src = r.sharedMaterial; break; }
            var m = src != null ? new Material(src) : new Material(Shader.Find("Standard"));
            if (m.HasProperty("_VertexColor")) m.SetFloat("_VertexColor", 1f);
            var tint = go.AddComponent<SeaTint>(); tint.wave = m;
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (r.name == "BG_Mar") { tint.bg = r.material; break; }
            if (tint.bg != null) { tint.bgDay = tint.bg.color; }
            if (m.HasProperty("_Color")) tint.waveDay = m.color;
            mr.sharedMaterial = m; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; mr.receiveShadows = false;
            mesh.bounds = new Bounds(new Vector3(SeaX0 - SeaNX * SeaCell * 0.5f, SeaH, 0f), new Vector3(SeaNX * SeaCell, 20f, SeaNZ * SeaCell));
            return go;
        }

        static Vector3[] s_SeaV; static float s_SeaNight, s_SeaGlit; static Vector3 s_SeaCam;

        static void AnimateSea(Mesh mesh, Vector3[] baseV, ref Color[] cols, float t)
        {
            if (s_SeaV == null || s_SeaV.Length != baseV.Length) s_SeaV = new Vector3[baseV.Length];
            var v = s_SeaV;
            if (cols == null) cols = new Color[baseV.Length];
            // ao pôr do sol as cristas apanham o laranja do céu; à noite voltam a ser frias
            var deep = new Color(0.62f, 0.7f, 1f); var crest = Color.Lerp(new Color(3.6f, 2.1f, 1.3f), new Color(1f, 0.97f, 0.95f), s_SeaNight);
            for (int i = 0; i < v.Length; i++)
            {
                var p = baseV[i];
                float h = Mathf.Sin(p.x * 0.11f + t * 0.9f) * 0.22f + Mathf.Sin(p.z * 0.13f - p.x * 0.09f - t * 0.7f) * 0.16f + Mathf.Sin((p.x + p.z) * 0.31f + t * 1.6f) * 0.06f;
                v[i] = new Vector3(p.x, p.y + h, p.z);
                cols[i] = Color.Lerp(deep, crest, Mathf.InverseLerp(0.12f, 0.42f, h));
                // estrada de sol: reflexo dourado na água, na direção do sol (a oeste da câmara)
                float gx = s_SeaCam.x - p.x;
                if (gx > 2f && s_SeaGlit > 0.01f)
                {
                    float gw = 1.6f + gx * 0.034f, gz = (p.z - s_SeaCam.z) / gw;
                    if (gz > 2.6f || gz < -2.6f) continue;
                    float g = Mathf.Exp(-gz * gz) * (0.4f + 0.6f * Mathf.InverseLerp(-0.15f, 0.3f, h)) * Mathf.Clamp01((gx - 8f) / 40f) * s_SeaGlit;
                    cols[i] += new Color(2.5f, 1.35f, 0.55f, 0f) * g;
                }
            }
            mesh.vertices = v; mesh.colors = cols; mesh.RecalculateNormals();
        }

        // ------------------------------------------------------------------ helpers
        static Material Lit(Color c, Color? emission)
        {
            var m = new Material(Shader.Find("Standard")) { color = c };
            if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            m.SetFloat("_Glossiness", 0.25f);
            return m;
        }

        static Material BeamMaterial()
        {
            var sh = Shader.Find("Legacy Shaders/Particles/Additive") ?? Shader.Find("Sprites/Default");
            var m = new Material(sh);
            var tex = new Texture2D(64, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < 64; y++)
            {
                float v = y / 63f;
                for (int x = 0; x < 64; x++)
                {
                    float side = Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(x / 63f - 0.5f) * 2f), 2.2f); // suave nos lados
                    tex.SetPixel(x, y, new Color(1f, 1f, 1f, side * Mathf.Pow(1f - v, 1.3f)));                 // forte em baixo, some em cima
                }
            }
            tex.Apply();
            m.mainTexture = tex;
            m.SetColor("_TintColor", new Color(1f, 0.78f, 0.35f, 0.05f));
            return m;
        }

        static Transform MakeBoat(Color col, int seed)
        {
            var prefab = Resources.Load<GameObject>(seed % 2 == 1 ? "Cutscenes/Pesqueiro" : "Cutscenes/Saveiro");
            if (prefab == null) return MakeBoatPrimitive(col, seed);
            var root = new GameObject("Boat_" + seed).transform;
            var m = Object.Instantiate(prefab, root, false); m.transform.localPosition = Vector3.zero; m.transform.localRotation = Quaternion.identity; m.transform.localScale = Vector3.one * (1.15f + 0.1f * (seed % 3));
            var sail = Color.Lerp(new Color(0.97f, 0.92f, 0.8f), col, seed % 2 == 0 ? 0f : 0.35f);
            foreach (var r in m.GetComponentsInChildren<Renderer>())
            {
                var ms = r.sharedMaterials;
                for (int k = 0; k < ms.Length; k++)
                {
                    string n = ms[k] != null ? ms[k].name : "";
                    ms[k] = n.Contains("Hull") ? Lit(col, null)
                          : n.Contains("Deck") ? Lit(new Color(0.62f, 0.45f, 0.28f), null)
                          : n.Contains("Stripe") ? Lit(new Color(0.96f, 0.94f, 0.88f), null)
                          : n.Contains("Sail2") ? Lit(sail * 0.92f, null)
                          : n.Contains("Sail") ? Lit(sail, null)
                          : n.Contains("Accent") ? Lit(new Color(1f, 0.55f, 0.15f), null)
                          : n.Contains("Glass") ? Lit(new Color(0.45f, 0.7f, 0.85f), new Color(0.05f, 0.1f, 0.14f))
                          : Lit(new Color(0.12f, 0.1f, 0.13f), null);
                }
                r.sharedMaterials = ms;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return root;
        }

        static Transform MakeBoatPrimitive(Color col, int seed)
        {
            var root = new GameObject("Boat_" + seed).transform;
            Part(root, PrimitiveType.Cube, new Vector3(0f, 0.25f, 0f), new Vector3(7.5f, 1.1f, 2.6f), col);
            Part(root, PrimitiveType.Cube, new Vector3(0.8f, 1.7f, 0f), new Vector3(2.2f, 1.4f, 1.8f), new Color(0.96f, 0.92f, 0.82f));
            return root;
        }

        static void Part(Transform parent, PrimitiveType type, Vector3 p, Vector3 scale, Color col)
        {
            var g = GameObject.CreatePrimitive(type); Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false); g.transform.localPosition = p; g.transform.localScale = scale;
            g.GetComponent<Renderer>().material = Lit(col, null);
        }
    }

    /// <summary>Escurece o mar (ondas + plano de fundo) à noite e repõe a cor original no fim da cutscene.</summary>
    public class SeaTint : MonoBehaviour
    {
        public Material wave, bg; public Color bgDay, waveDay;
        public void Apply(float night)
        {
            var dark = new Color(0.05f, 0.09f, 0.22f);
            var dusk = new Color(0.17f, 0.25f, 0.46f); // mar ao pôr do sol: azul profundo em vez do ciano do dia
            if (bg != null) bg.color = Color.Lerp(Color.Lerp(bgDay, dusk, 0.8f), dark, night);
            if (wave != null && wave.HasProperty("_Color")) wave.color = Color.Lerp(Color.Lerp(waveDay, dusk, 0.8f), dark, night * 0.9f);
        }
        void OnDestroy() { if (bg != null) bg.color = bgDay; }
    }

    /// <summary>Encaixa o rádio na mão (em punho): centro dentro dos dedos dobrados, antena para o lado do polegar, ecrã virado para fora da palma.</summary>
    public class RadioGrip : MonoBehaviour
    {
        public Animator anim;
        public bool left = true;
        public float size = 1f;                                        // multiplicador do tamanho (relativo à mão)
        public Vector3 offset = new Vector3(0.78f, 0.32f, 0.05f);      // dedos / palma / polegar, em comprimentos de mão
        public Vector3 euler;                                          // afinação extra
        public float screenSign = -1f;                                 // ecrã do modelo em -Z
        void LateUpdate()
        {
            if (anim == null) return;
            var h = anim.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var m1 = anim.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            var m3 = anim.GetBoneTransform(left ? HumanBodyBones.LeftMiddleDistal : HumanBodyBones.RightMiddleDistal);
            var i1 = anim.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal);
            var p1 = anim.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal);
            if (h == null || m1 == null || m3 == null || i1 == null || p1 == null) return;
            var fd = m1.position - h.position; float len = fd.magnitude; if (len < 1e-5f) return; fd /= len;
            var up = Vector3.ProjectOnPlane(i1.position - p1.position, fd).normalized;
            var palm = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(m3.position - m1.position, fd), up).normalized;
            if (palm.sqrMagnitude < 0.5f) palm = Vector3.Cross(fd, up);
            transform.position = h.position + (fd * offset.x + palm * offset.y + up * offset.z) * len;
            transform.rotation = Quaternion.LookRotation(palm * screenSign, up) * Quaternion.Euler(euler);
            transform.localScale = Vector3.one * (1.7f * len / 0.105f) * size;
        }
    }
}
