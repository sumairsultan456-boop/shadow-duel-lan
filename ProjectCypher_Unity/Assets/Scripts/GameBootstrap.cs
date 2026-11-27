using UnityEngine;
using ProjectCypher.Combat;
using ProjectCypher.Import;
using ProjectCypher.Input;
using ProjectCypher.Networking;
using ProjectCypher.Presentation;
using ProjectCypher.UI;

namespace ProjectCypher
{
    /// <summary>
    /// Self-assembling runtime entry point for Project Cypher (Shadow Duel: LAN).
    /// Marked with [RuntimeInitializeOnLoadMethod] so the game boots cleanly on Android
    /// regardless of scene hierarchy setup:
    /// 1. Locks 60 FPS target frame rate and landscape orientation.
    /// 2. Loads the Dojo multi-layer parallax arena from Assets/Resources/SF2/.
    /// 3. Spawns both 67/75-node XML + .bin SilhouetteFighterRenderers with Katana & Nunchaku models.
    /// 4. Spawns pooled CombatVfxController (hit_blade, block, critical atlases) and CombatAudioController (21 WAV SFX).
    /// 5. Spawns NetworkMatchController (UDP LAN Discovery 47777 + Session 47778) and CypherUIManager (UGUI Canvas).
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        private static bool _bootstrapped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoBootstrap()
        {
            if (_bootstrapped || FindObjectOfType<GameBootstrap>() != null)
                return;

            var go = new GameObject("ProjectCypher_Root");
            DontDestroyOnLoad(go);
            go.AddComponent<GameBootstrap>();
        }

        private NetworkMatchController _matchController;
        private SilhouetteFighterRenderer _view0;
        private SilhouetteFighterRenderer _view1;
        private FightCameraController _cameraController;
        private CombatAudioController _audioController;
        private CombatVfxController _vfxController;
        private CypherUIManager _uiManager;

        private void Awake()
        {
            _bootstrapped = true;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Screen.autorotateToLandscapeLeft = true;
            Screen.autorotateToLandscapeRight = true;
            Screen.autorotateToPortrait = false;
            Screen.autorotateToPortraitUpsideDown = false;
            Screen.orientation = ScreenOrientation.AutoRotation;

            // 1. Setup Main Camera + FightCameraController
            Camera mainCam = Camera.main;
            if (mainCam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                camGo.tag = "MainCamera";
                mainCam = camGo.GetComponent<Camera>();
            }
            _cameraController = mainCam.gameObject.GetComponent<FightCameraController>();
            if (_cameraController == null)
                _cameraController = mainCam.gameObject.AddComponent<FightCameraController>();

            // 2. Load Authentic Dojo Arena Layers
            var arenaGo = new GameObject("DojoArena");
            arenaGo.transform.SetParent(transform, false);
            var dojoLoader = arenaGo.AddComponent<DojoArenaLoader>();
            dojoLoader.LoadDojo("SF2");

            // 3. Create Fighter 0 & Fighter 1 Authentic Silhouette Renderers
            _view0 = CreateSilhouetteFighter(0, WeaponType.Katana, new Color(0.06f, 0.06f, 0.09f, 1f), new Color(0.22f, 0.22f, 0.28f, 1f));
            _view1 = CreateSilhouetteFighter(1, WeaponType.Nunchaku, new Color(0.12f, 0.07f, 0.07f, 1f), new Color(0.28f, 0.18f, 0.14f, 1f));

            // 4. Initialize Pooled Combat Audio & Sprite VFX
            var audioGo = new GameObject("CombatAudio");
            audioGo.transform.SetParent(transform, false);
            _audioController = audioGo.AddComponent<CombatAudioController>();

            var vfxGo = new GameObject("CombatVfx");
            vfxGo.transform.SetParent(transform, false);
            _vfxController = vfxGo.AddComponent<CombatVfxController>();
            _vfxController.Initialize("SF2");

            // 5. Initialize Input & LAN Match Controller
            var localTouch = new LocalTouchInput();
            var combinedInput = new KeyboardDebugInput(false, localTouch);

            _matchController = gameObject.AddComponent<NetworkMatchController>();
            _matchController.InitializeViews(_view0, _view1, combinedInput);

            // Wire Combat & Round Feedback Events
            _matchController.Simulation.OnMoveStarted += (_, sfxKey) => _audioController?.PlaySwingKey(sfxKey);
            _matchController.Simulation.OnJumpStarted += _ => _audioController?.PlayJump();
            _matchController.OnRemoteMoveStarted += (_, sfxKey) => _audioController?.PlaySwingKey(sfxKey);
            _matchController.OnRemoteJump += _ => _audioController?.PlayJump();
            _matchController.OnHitFeedback += HandleHitFeedback;
            _matchController.Rounds.OnRoundStarted += _ => _audioController?.PlayRoundGong();
            _matchController.Rounds.OnMatchEnded += _ => _audioController?.PlayMatchVictory();

            // 6. Initialize Complete UGUI Canvas Interface
            var uiGo = new GameObject("CypherUIManager");
            uiGo.transform.SetParent(transform, false);
            _uiManager = uiGo.AddComponent<CypherUIManager>();
            _uiManager.Initialize(_matchController, localTouch, _audioController);
        }

        private SilhouetteFighterRenderer CreateSilhouetteFighter(int index, WeaponType initialWeapon, Color bodyColor, Color weaponColor)
        {
            var go = new GameObject($"SilhouetteFighter_{index}");
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SilhouetteFighterRenderer>();
            renderer.ConfigureColors(bodyColor, weaponColor);
            renderer.Initialize("SF2", initialWeapon);
            return renderer;
        }

        private void HandleHitFeedback(HitEvent ev)
        {
            WeaponType attackerWeapon = _matchController.Simulation.Fighters[ev.AttackerIndex].EquippedWeapon;
            _audioController?.OnCombatHit(ev, attackerWeapon);
            _vfxController?.SpawnHitEffect(ev);

            if (ev.DefenderIndex == 0) _view0?.TriggerHitFlash(ev.WasBlocked);
            else _view1?.TriggerHitFlash(ev.WasBlocked);

            if (_cameraController != null)
            {
                if (ev.CausedKnockdown)
                    _cameraController.TriggerShake(0.14f, 0.22f);
                else if (!ev.WasBlocked)
                    _cameraController.TriggerShake(0.06f, 0.10f);
            }
        }

        private void LateUpdate()
        {
            if (_matchController == null || _matchController.Simulation == null || _cameraController == null)
                return;

            FighterState f0 = _matchController.Simulation.Fighters[0];
            FighterState f1 = _matchController.Simulation.Fighters[1];
            _cameraController.UpdateCamera(f0, f1, Time.deltaTime);
        }
    }
}
