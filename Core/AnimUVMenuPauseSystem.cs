using Game;
using Game.Rendering;
using Game.SceneFlow;
using Game.UI.Editor;
using Game.UI.InGame;
using Colossal.Serialization.Entities;
using UnityEngine;
using UnityEngine.Scripting;

namespace AnimUV_Plus.Systems
{
    public partial class AnimUVMenuPauseSystem : GameSystemBase
    {
        private const string kTimeGlobal = "animuv_MenuAwareSimulationTimeSeconds";
        private const string kValidGlobal = "animuv_MenuAwareSimulationTimeValid";
        private readonly AnimationClock m_Clock = new AnimationClock();

        private RenderingSystem m_RenderingSystem;
        private GameScreenUISystem m_GameScreenUISystem;
        private EditorScreenUISystem m_EditorScreenUISystem;
        private bool m_GameMenuPauseArmed;

        [Preserve]
        protected override void OnCreate()
        {
            base.OnCreate();

            m_RenderingSystem = World.GetOrCreateSystemManaged<RenderingSystem>();
            m_GameScreenUISystem = World.GetOrCreateSystemManaged<GameScreenUISystem>();
            m_EditorScreenUISystem = World.GetOrCreateSystemManaged<EditorScreenUISystem>();
            ResetClock();
            Enabled = GameManager.instance.gameMode.IsGameOrEditor();
        }

        [Preserve]
        protected override void OnDestroy()
        {
            InvalidateTime();
            base.OnDestroy();
        }

        [Preserve]
        protected override void OnGamePreload(Purpose purpose, GameMode mode)
        {
            base.OnGamePreload(purpose, mode);
            Enabled = mode.IsGameOrEditor();
            ResetClock();
        }

        [Preserve]
        protected override void OnUpdate()
        {
            if (m_RenderingSystem == null)
            {
                return;
            }

            PublishTime(m_Clock.Advance(
                m_RenderingSystem.frameIndex,
                m_RenderingSystem.frameTime,
                IsFullScreenMenuActive()));
        }
        private bool IsFullScreenMenuActive()
        {
            if (GameManager.instance.gameMode.IsEditor())
            {
                return m_EditorScreenUISystem != null &&
                       (m_EditorScreenUISystem.activeScreen == EditorScreenUISystem.EditorScreen.PauseMenu ||
                        m_EditorScreenUISystem.activeScreen == EditorScreenUISystem.EditorScreen.Options);
            }

            if (!GameManager.instance.gameMode.IsGame() ||
                GameManager.instance.state != GameManager.State.WorldReady ||
                GameManager.instance.isGameLoading ||
                m_GameScreenUISystem == null)
            {
                return false;
            }

            GameScreenUISystem.GameScreen activeScreen = m_GameScreenUISystem.activeScreen;
            if (activeScreen == GameScreenUISystem.GameScreen.Main ||
                activeScreen == GameScreenUISystem.GameScreen.FreeCamera)
            {
                m_GameMenuPauseArmed = true;

                return false;
            }

            if (!m_GameMenuPauseArmed)
            {
                return false;
            }

            return activeScreen >= GameScreenUISystem.GameScreen.PauseMenu;
        }
        private static void PublishTime(float timeSeconds)
        {
            Shader.SetGlobalFloat(kTimeGlobal, Mathf.Max(0f, timeSeconds));
            Shader.SetGlobalFloat(kValidGlobal, 1f);
        }

        private static void InvalidateTime()
        {
            Shader.SetGlobalFloat(kValidGlobal, 0f);
        }

        private void ResetClock()
        {
            m_Clock.Reset();
            m_GameMenuPauseArmed = false;
            InvalidateTime();
        }
    }

    internal sealed class AnimationClock
    {
        private bool m_HasSample;
        private bool m_WasPaused;
        private uint m_LastFrame;
        private float m_LastFraction;
        private double m_Seconds;

        internal float Advance(uint frame, float fraction, bool paused)
        {
            if (m_HasSample && !paused && !m_WasPaused)
            {
                double delta = unchecked((int)(frame - m_LastFrame)) +
                    (double)fraction - m_LastFraction;
                if (delta > 0.0)
                    m_Seconds += delta / 60.0;
            }

            // Keep sampling while paused so the clock doesn't jump on resume.
            m_LastFrame = frame;
            m_LastFraction = fraction;
            m_WasPaused = paused;
            m_HasSample = true;
            return (float)m_Seconds;
        }

        internal void Reset()
        {
            m_HasSample = false;
            m_Seconds = 0.0;
        }
    }
}
