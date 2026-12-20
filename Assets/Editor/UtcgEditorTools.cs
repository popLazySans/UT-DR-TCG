// UtcgEditorTools.cs — editor-only helpers: play the game scene from the menu or the
// command line, optionally saving Game-view screenshots so the UI can be checked
// without a person at the screen.
//
//   Unity.exe -projectPath <project> -executeMethod UTCG.EditorTools.UtcgEditorTools.PlayFromCommandLine
//             [-utcgShotDir <folder>] [-utcgSeed <n>]
//
// With -utcgShotDir the runner saves game_1..4.png: the fresh board, the start of our first
// turn (after the bot's turn when it plays first), a hand card selected (place highlights)
// and the soul selected in Fight phase after a summon (move highlights + a monster tile).
// With -utcgSeed the game is restarted with that seed so the shots are reproducible
// (seed 7: bot plays first).
using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UTCG.Core;
using UTCG.Presentation;

namespace UTCG.EditorTools
{
    public static class UtcgEditorTools
    {
        public const string ScenePath = "Assets/Scenes/Game.unity";
        internal const string ShotDirKey = "UTCG.ShotDir";
        internal const string SeedKey = "UTCG.Seed";

        [MenuItem("UTCG/Play Game Scene")]
        public static void PlayGameScene() => StartPlay(null, 0);

        [MenuItem("UTCG/Play and Capture Screenshots")]
        public static void PlayAndCaptureMenu()
        {
            var dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), "Screenshots");
            StartPlay(dir, 7);
        }

        /// <summary>Entry point for -executeMethod; reads the optional -utcgShotDir / -utcgSeed arguments.</summary>
        public static void PlayFromCommandLine()
        {
            var args = Environment.GetCommandLineArgs();
            string dir = null; uint seed = 0;
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-utcgShotDir", StringComparison.OrdinalIgnoreCase)) dir = args[i + 1];
                else if (string.Equals(args[i], "-utcgSeed", StringComparison.OrdinalIgnoreCase)) uint.TryParse(args[i + 1], out seed);
            }
            StartPlay(dir, seed);
        }

        private static int _waitFrames;
        private static string _pendingDir;
        private static uint _pendingSeed;

        private static void StartPlay(string shotDir, uint seed)
        {
            _pendingDir = shotDir;
            _pendingSeed = seed;
            _waitFrames = 0;
            EditorApplication.update -= WaitThenPlay;
            EditorApplication.update += WaitThenPlay;
        }

        // Entering play mode straight from -executeMethod races the editor's own start-up,
        // so wait until nothing is compiling or importing and a few frames have passed.
        private static void WaitThenPlay()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) { _waitFrames = 0; return; }
            if (++_waitFrames < 10) return;
            EditorApplication.update -= WaitThenPlay;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (SceneManager.GetActiveScene().path != ScenePath)
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            if (!string.IsNullOrEmpty(_pendingDir))
            {
                Directory.CreateDirectory(_pendingDir);
                SessionState.SetString(ShotDirKey, _pendingDir);
                SessionState.SetInt(SeedKey, (int)_pendingSeed);
            }
            EditorApplication.EnterPlaymode();
        }
    }

    /// <summary>
    /// Runs after the play-mode domain reload. When a screenshot folder was requested it
    /// maximises the Game view, optionally restarts the game with a fixed seed, drives a few
    /// clicks through GameController and saves game_1..4.png; play mode keeps running after.
    /// </summary>
    [InitializeOnLoad]
    internal static class UtcgScreenshotRunner
    {
        private enum Step { Fresh, WaitMyTurn, Hand, Summon, Done }

        private const int MaxFrames = 3000;   // give up (and leave play mode running) after ~50 s
        private static string _dir;
        private static uint _seed;
        private static int _frame, _stepFrame;
        private static Step _step;

        static UtcgScreenshotRunner()
        {
            if (!EditorApplication.isPlayingOrWillChangePlaymode) return;
            _dir = SessionState.GetString(UtcgEditorTools.ShotDirKey, "");
            if (string.IsNullOrEmpty(_dir)) return;
            _seed = (uint)SessionState.GetInt(UtcgEditorTools.SeedKey, 0);
            SessionState.EraseString(UtcgEditorTools.ShotDirKey);
            SessionState.EraseInt(UtcgEditorTools.SeedKey);
            _step = Step.Fresh;
            FocusGameView();
            EditorApplication.update += Tick;
        }

        private static void FocusGameView()
        {
            var t = Type.GetType("UnityEditor.GameView,UnityEditor");
            if (t == null) return;
            var w = EditorWindow.GetWindow(t);
            if (w == null) return;
            w.Focus();
            w.maximized = true;
        }

        // null until the controller has started its first game
        private static GameController Ctrl()
        {
            var ctrl = UnityEngine.Object.FindFirstObjectByType<GameController>();
            return ctrl != null && ctrl.State != null ? ctrl : null;
        }

        private static void Tick()
        {
            if (!EditorApplication.isPlaying) { EditorApplication.update -= Tick; return; }
            _frame++;
            try
            {
                var c = Ctrl();
                if (_frame == 2 && _seed != 0 && c != null) { c.Seed = _seed; c.NewGame(); }
                if (c != null) Advance(c);
            }
            catch (Exception e)
            {
                Debug.LogWarning("UTCG: screenshot script failed at frame " + _frame + " (" + _step + "): " + e.Message);
                _step = Step.Done;
            }
            if (_frame > MaxFrames && _step != Step.Done)
            {
                Debug.LogWarning("UTCG: screenshot script timed out at step " + _step);
                _step = Step.Done;
            }
            if (_step == Step.Done) EditorApplication.update -= Tick;
        }

        private static void Advance(GameController c)
        {
            switch (_step)
            {
                case Step.Fresh:
                    if (_frame >= 20) { Shot(1); _step = Step.WaitMyTurn; }
                    break;
                case Step.WaitMyTurn:
                    // with the bot playing first this waits for its whole turn (BotDelay per action)
                    if (_frame >= 60 && c.IsMyTurn) { Shot(2); _step = Step.Hand; _stepFrame = _frame; }
                    break;
                case Step.Hand:
                    if (_frame == _stepFrame + 10) SelectHandMonster(c);
                    if (_frame == _stepFrame + 40) { Shot(3); _step = Step.Summon; _stepFrame = _frame; }
                    break;
                case Step.Summon:
                    if (_frame == _stepFrame + 10) SummonAndSelectSoul(c);
                    if (_frame == _stepFrame + 40) { Shot(4); _step = Step.Done; }
                    break;
            }
        }

        private static void Shot(int n)
        {
            var path = Path.Combine(_dir, "game_" + n + ".png");
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("UTCG: screenshot " + path + " (" + Screen.width + "x" + Screen.height + ")");
        }

        // my turn: draw if needed, then click the first monster card in hand -> green "place" cells
        private static void SelectHandMonster(GameController c)
        {
            if (!c.IsMyTurn) { Debug.Log("UTCG: not my turn at frame " + _frame + ", skipping hand script"); return; }
            if (c.State.Phase == Phase.Draw) c.DoAction(GameAction.Draw(DrawSource.Deck));
            foreach (var inst in c.State.Players[GameController.ME].Hand)
            {
                var card = c.State.Cards[inst.Cid];
                if (card.cardType != CardType.Monster) continue;
                c.OnHandCard(inst, card, true);
                return;
            }
        }

        // place it on the first free own cell, end Act, click the soul -> yellow "move" cells
        private static void SummonAndSelectSoul(GameController c)
        {
            if (!c.IsMyTurn) return;
            var cells = GameEngine.PlaceCells(c.State, GameController.ME);
            if (cells.Count > 0) c.OnCell(cells[0].r, cells[0].c);
            if (c.State.Phase == Phase.Act) c.DoAction(GameAction.EndAct());
            var soul = c.State.SoulOf(GameController.ME);
            c.OnCell(soul.Row, soul.Col);
        }
    }
}
