using UnityEngine;

namespace FPSLAN
{
    /// <summary>
    /// Comandos de um frame para controlar um Player. Vêm do teclado/rato (humano) ou do BotBrain (bot),
    /// para que o movimento e o combate usem exatamente o mesmo código.
    /// </summary>
    public struct PlayerCommands
    {
        public Vector2 move;
        public Vector2 lookDelta;    // humano: delta do rato (graus)
        public bool absoluteAim;     // bot: usa yaw/pitch absolutos
        public float yaw, pitch;
        public bool sprint;
        public bool crouch;          // manter agachado (a correr: slide)
        public bool crouchPressed;
        public bool jumpPressed;
        public bool fire;
        public bool meleePressed;
        public bool superPressed;
        public bool interact;
        public bool leanLeft, leanRight;              // teclas de inclinar premidas
        public bool leanLeftPressed, leanRightPressed;
        public bool aim;                              // botão direito: mirar (todas as personagens; só visual + zoom)
        public bool leanToggle;                       // modo alternar (definição do jogador); falso = manter premido

        public static PlayerCommands FromHuman(bool allowed)
        {
            if (!allowed) return default;
            var local = PlayerNetwork.Local;
            bool aimHeld = InputReader.AimHeld && local != null && local.Brawler != null;
            bool aiming = aimHeld && local.Brawler.firstPerson.rig == RigStyle.Sniper;
            // a mirar: sensibilidade da luneta, mais baixa quanto maior o zoom (o mesmo gesto move o mesmo no ecrã);
            // as outras personagens têm um zoom ligeiro e a sensibilidade baixa na mesma proporção
            float sensitivity = aiming ? GameSession.AimSensitivity * GameSession.ScopeFieldOfView / GameSession.ScopeDefaultFov :
                aimHeld && local.Motor != null && local.Motor.IsAiming ? GameSession.AimFov / GameSession.NormalFov : 1f;
            return new PlayerCommands
            {
                move = InputReader.Move,
                lookDelta = InputReader.Look * GameSession.Sensitivity * sensitivity,
                sprint = InputReader.Sprint,
                crouch = InputReader.CrouchHeld,
                crouchPressed = InputReader.CrouchPressed,
                jumpPressed = InputReader.JumpPressed,
                fire = InputReader.Fire,
                meleePressed = InputReader.MeleePressed,
                superPressed = InputReader.SuperPressed,
                interact = InputReader.InteractHeld,
                leanLeft = InputReader.LeanLeftHeld,
                leanRight = InputReader.LeanRightHeld,
                leanLeftPressed = InputReader.LeanLeftPressed,
                leanRightPressed = InputReader.LeanRightPressed,
                aim = aimHeld,
                leanToggle = GameSession.LeanToggle,
            };
        }
    }

    public static class CombatMath
    {
        static readonly RaycastHit[] s_Hits = new RaycastHit[24];

        /// <summary>
        /// Camadas que bloqueiam ataques e linha de visão. Exclui "Ignore Raycast" (usada pelas barreiras invisíveis
        /// do mapa: água e limites, que travam o movimento mas deixam passar tiros).
        /// </summary>
        public static int ShotMask => Physics.DefaultRaycastLayers;

        /// <summary>Primeiro ponto atingido ao longo de um raio, ignorando os colisores do próprio jogador.</summary>
        public static bool Raycast(Vector3 origin, Vector3 dir, float maxDist, PlayerNetwork ignore, out RaycastHit best)
        {
            best = default;
            int n = Physics.RaycastNonAlloc(origin, dir, s_Hits, maxDist, ShotMask, QueryTriggerInteraction.Ignore);
            float bestDist = float.MaxValue;
            bool found = false;
            for (int i = 0; i < n; i++)
            {
                var h = s_Hits[i];
                if (h.distance >= bestDist) continue;
                if (ignore != null && h.collider.transform.IsChildOf(ignore.transform)) continue;
                best = h;
                bestDist = h.distance;
                found = true;
            }
            return found;
        }

        /// <summary>Chão por baixo de um ponto (ignora o próprio jogador).</summary>
        public static Vector3 GroundBelow(Vector3 point, PlayerNetwork ignore)
        {
            if (Raycast(point + Vector3.up * 0.3f, Vector3.down, 40f, ignore, out var hit)) return hit.point;
            return point;
        }

        /// <summary>Ponto para onde o jogador está a apontar (ou o ponto máximo do alcance).</summary>
        public static Vector3 AimPoint(PlayerNetwork shooter, float range)
        {
            var origin = shooter.Motor.EyePosition;
            var dir = shooter.Motor.AimDirection;
            if (Raycast(origin, dir, range, shooter, out var hit)) return hit.point;
            // Sem nada à frente: cai no chão por baixo do ponto máximo
            var far = origin + dir * range;
            if (Raycast(far + Vector3.up * 0.5f, Vector3.down, 50f, shooter, out var down)) return down.point;
            return far;
        }

        /// <summary>Velocidade inicial de um arco com gravidade que cai exatamente em 'to'.</summary>
        public static Vector3 ArcVelocity(Vector3 from, Vector3 to, float gravity, float horizontalSpeed, float minTime, float maxTime, out float flightTime)
        {
            var delta = to - from;
            float horizontal = new Vector2(delta.x, delta.z).magnitude;
            flightTime = Mathf.Clamp(horizontal / Mathf.Max(1f, horizontalSpeed), minTime, maxTime);
            var g = Vector3.down * gravity;
            return (delta - 0.5f * g * flightTime * flightTime) / flightTime;
        }

        /// <summary>Consegue VER o outro (linha de vista e sem fumo pelo meio). Para bots e interface, não para tiros.</summary>
        public static bool CanSee(PlayerNetwork from, PlayerNetwork to) =>
            HasLineOfSight(from, to) && !CombatSystem.SmokeBlocks(from.Motor.EyePosition, to.transform.position + Vector3.up * 1.3f);

        public static bool HasLineOfSight(PlayerNetwork from, PlayerNetwork to)
        {
            var a = from.Motor.EyePosition;
            var b = to.transform.position + Vector3.up * 1.3f;
            var d = b - a;
            float dist = d.magnitude;
            if (dist < 0.01f) return true;
            if (!Raycast(a, d / dist, dist, from, out var hit)) return true;
            return hit.collider.transform.IsChildOf(to.transform);
        }

        // ------------------------------------------------------------------ headshots

        /// <summary>Centro da zona da cabeça acima dos pés (cabeça chibi grande, cápsula de 1,8 m).</summary>
        public const float HeadCenterHeight = 1.5f;
        /// <summary>Raio da zona da cabeça.</summary>
        public const float HeadRadius = 0.3f;
        /// <summary>Altura mínima do ponto de impacto para contar como cabeça (abaixo disto é tronco/ombros).</summary>
        public const float HeadMinHitHeight = 1.18f;

        /// <summary>
        /// Deteção de headshot: o raio do disparo tem de passar pela esfera da cabeça E o ponto de impacto tem de estar
        /// acima dos ombros. Sem raio (rayDir = 0) usa só a altura do impacto (compatível com o comportamento antigo).
        /// </summary>
        public static bool IsHeadshot(PlayerHealth victim, Vector3 hitPoint, Vector3 rayOrigin, Vector3 rayDir)
        {
            if (victim == null) return false;
            // Agachado/slide: a cabeça está mais baixa
            var motor = victim.GetComponent<PlayerMotor>();
            float drop = motor != null ? motor.CrouchDrop : 0f;
            // Inclinado (Q/E): a cabeça está deslocada para o lado (e um pouco mais baixa)
            var lean = motor != null ? motor.LeanHeadOffset : Vector3.zero;
            return IsHeadshot(victim.transform.position - Vector3.up * drop + lean, hitPoint, rayOrigin, rayDir);
        }

        public static bool IsHeadshot(Vector3 victimFeet, Vector3 hitPoint, Vector3 rayOrigin, Vector3 rayDir)
        {
            float hitHeight = hitPoint.y - victimFeet.y;
            if (rayDir.sqrMagnitude < 0.0001f) return hitHeight >= CombatSystem.HeadshotHeight;
            if (hitHeight < HeadMinHitHeight) return false;
            var dir = rayDir.normalized;
            var head = victimFeet + Vector3.up * HeadCenterHeight;
            // Distância do centro da cabeça à reta do disparo
            float along = Vector3.Dot(head - rayOrigin, dir);
            var closest = rayOrigin + dir * Mathf.Max(0f, along);
            return (head - closest).sqrMagnitude <= HeadRadius * HeadRadius;
        }
    }
}
