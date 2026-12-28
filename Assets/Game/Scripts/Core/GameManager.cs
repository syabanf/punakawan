using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Scripting;
using UnityEngine.SceneManagement;

namespace Akik
{
    public enum GameState { Title, Playing, Dialogue, Cutscene, Paused, Upgrade, Wardrobe, Ended }

    /// <summary>Owns the game state and is the only code that writes Time.timeScale.</summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }
        public static bool Playing => I && I.State == GameState.Playing;

        public GameState State { get; private set; } = GameState.Title;
        public event Action<GameState> StateChanged;

        /// <summary>The automated play-through runs the clock faster than 1.</summary>
        public static float TestSpeed = 1;

        float hitStopUntil, slowUntil, slowScale = 1;

        void Awake() => I = this;

        IEnumerator Start()
        {
            Set(GameState.Title);
            if (!Siege.Again) yield break;
            Siege.Again = false;
            yield return null;
            BeginSiege();
        }

        public void Set(GameState next)
        {
            State = next;
            bool pointer = next is GameState.Title or GameState.Paused or GameState.Upgrade or GameState.Wardrobe or GameState.Ended;
            Cursor.lockState = pointer ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = pointer;
            StateChanged?.Invoke(next);
        }

        public void Begin(bool continueSave)
        {
            if (continueSave) SaveSystem.Load();
            else SaveSystem.Delete();
            Set(GameState.Playing);
            QuestLine.I.Begin();
        }

        /// <summary>The sky mode, apart from the story and its save.</summary>
        public void BeginSiege()
        {
            Siege.Begin();
            Set(GameState.Playing);
        }

        /// <summary>Petruk changes clothes in the world, so not while someone is after him.</summary>
        public void OpenWardrobe()
        {
            if (!EnemyDirector.I.InCombat && PlayerController.I.Motion == Motion.Ground)
            {
                Set(GameState.Wardrobe);
                return;
            }
            Set(GameState.Playing);
            Hud.I.Float(Loc.T("Tidak bisa ganti busana sekarang", "You cannot change clothes right now"), Palette.Fog);
        }

        public void HitStop(float seconds) => hitStopUntil = Time.unscaledTime + seconds;

        public void SlowMotion(float seconds, float scale = 0.28f)
        {
            slowUntil = Time.unscaledTime + seconds;
            slowScale = scale;
        }

        void Update()
        {
            if (GameInput.Down(Act.Pause))
            {
                if (State == GameState.Playing) Set(GameState.Paused);
                else if (State is GameState.Paused or GameState.Upgrade or GameState.Wardrobe) Set(GameState.Playing);
            }
            else if (Siege.On) { }
            else if (GameInput.Down(Act.Upgrade))
            {
                if (State == GameState.Playing) Set(GameState.Upgrade);
                else if (State == GameState.Upgrade) Set(GameState.Playing);
            }
            else if (GameInput.Down(Act.Wardrobe))
            {
                if (State == GameState.Playing) OpenWardrobe();
                else if (State == GameState.Wardrobe) Set(GameState.Playing);
            }

            Time.timeScale = State is GameState.Paused or GameState.Upgrade ? 0
                : Time.unscaledTime < hitStopUntil ? 0.05f
                : Time.unscaledTime < slowUntil ? slowScale : TestSpeed;
        }

        /// <summary>Called by the web page: a browser frees the pointer on Escape without telling the game.</summary>
        [Preserve]
        void PointerFreed()
        {
            if (Playing) Set(GameState.Paused);
        }

        void OnDestroy() => Time.timeScale = 1;

        public void Restart() => SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);

        public IEnumerator RespawnPlayer()
        {
            yield return new WaitForSecondsRealtime(2.2f);
            yield return Hud.I.Fade(1);
            EncounterZone.ResetEngaged();
            PlayerController.I.Respawn();
            // Coming back empty-handed would make a lost boss fight harder each time.
            SaveSystem.Data.flasks = Mathf.Max(SaveSystem.Data.flasks, PlayerStats.FlaskCapacity / 2);
            yield return Hud.I.Fade(0);
        }
    }
}
