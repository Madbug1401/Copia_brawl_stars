namespace FPSLAN
{
    /// <summary>
    /// Mirar (botão direito, todas as personagens): só apresentação. Não mexe na velocidade, no dano nem nos tiros.
    /// O dono decide se pode mirar; os outros recebem o estado no bit 4 dos snapshots de movimento (sem tráfego extra)
    /// e desenham a pose de mira em 3.ª pessoa (<see cref="AimPoseLayer"/>).
    /// </summary>
    public partial class PlayerMotor
    {
        bool m_Aiming, m_RemoteAiming;

        /// <summary>A mirar (dono: comando atual; outros: último snapshot recebido).</summary>
        public bool IsAiming => IsOwner ? m_Aiming : m_RemoteAiming;

        void UpdateAim(in PlayerCommands cmd, bool alive)
        {
            // bloqueado: morto, a deslizar, projetado (salto/explosão). Queda, faca e ataques tratam-se no visual.
            m_Aiming = cmd.aim && alive && !m_Sliding && !m_Launched;
        }

        byte AimFlags() => (byte)(m_Aiming ? 16 : 0);

        void ApplyRemoteAim(bool aiming) => m_RemoteAiming = aiming;
    }
}
