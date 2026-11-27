using System.Collections.Generic;
using System.Net;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using ProjectCypher.Combat;
using ProjectCypher.Core;
using ProjectCypher.Input;
using ProjectCypher.Networking;
using ProjectCypher.Presentation;

namespace ProjectCypher.UI
{
    public enum CypherScreenState
    {
        MainMenu = 0,
        LanLobby = 1,
        LoadoutReady = 2,
        VersusIntro = 3,
        Fighting = 4,
        Paused = 5,
        Settings = 6
    }

    /// <summary>
    /// Complete Unity UGUI Canvas system for Project Cypher.
    /// Replaces all temporary OnGUI prototypes with a responsive 1920x1080 CanvasScaler UI
    /// styled in a dark martial-arts aesthetic (deep charcoal, warm parchment, crimson & gold accents).
    /// Covers Main Menu, Local Wi-Fi Lobby, Host/Join, Loadout & Ready-Up, VS Intro, Fight HUD,
    /// Touch Controls, Pause Menu, Round/Match Results, Rematch, and Settings.
    /// </summary>
    public class CypherUIManager : MonoBehaviour
    {
        private NetworkMatchController _matchController;
        private LocalTouchInput _touchInput;
        private CombatAudioController _audioController;

        private Font _font;
        private Canvas _canvas;
        private CypherScreenState _screenState = CypherScreenState.MainMenu;
        private CypherScreenState _previousScreenBeforeSettings = CypherScreenState.MainMenu;

        // Screen Panels
        private GameObject _mainMenuPanel;
        private GameObject _lanLobbyPanel;
        private GameObject _loadoutPanel;
        private GameObject _vsIntroPanel;
        private GameObject _fightHudPanel;
        private GameObject _pausePanel;
        private GameObject _matchOverPanel;
        private GameObject _settingsPanel;
        private TouchControlsCanvas _touchControlsCanvas;

        // LAN Lobby dynamic elements
        private Text _localIpText;
        private Text _lobbyStatusText;
        private InputField _manualIpInput;
        private Transform _hostListContainer;
        private float _hostListRefreshTimer;

        // Loadout & Ready dynamic elements
        private Text _loadoutRoleText;
        private Text _p1LoadoutSummaryText;
        private Text _p2LoadoutSummaryText;
        private Text _readyButtonLabel;
        private Image _readyButtonImage;
        private Button _startMatchHostBtn;
        private Button _retryConnectBtn;
        private readonly Dictionary<WeaponType, Outline> _weaponCardOutlines = new Dictionary<WeaponType, Outline>();
        private WeaponType _selectedWeapon = WeaponType.Katana;
        private bool _isPracticeMode;

        // Versus Intro dynamic elements
        private Text _vsP1Text;
        private Text _vsP2Text;
        private float _vsIntroTimer;

        // Fight HUD dynamic elements
        private Image _p1HealthFill;
        private Image _p2HealthFill;
        private Text _p1NameLabel;
        private Text _p2NameLabel;
        private Text _timerLabel;
        private Text _roundBannerLabel;
        private Text _p1ComboLabel;
        private Text _p2ComboLabel;
        private Text _netTelemetryLabel;
        private readonly Image[] _p1RoundDots = new Image[2];
        private readonly Image[] _p2RoundDots = new Image[2];

        // Match Result dynamic elements
        private Text _matchWinnerTitle;
        private Text _matchSubTitle;
        private Button _btnRematch;
        private Button _btnChangeLoadout;
        private Button _btnRetryReconnect;

        // Pause dynamic elements
        private Text _pauseNoticeLabel;
        private Button _btnPauseRestart;

        // Settings dynamic elements
        private Text _masterVolLabel;
        private Text _sfxVolLabel;
        private Text _btnScaleLabel;
        private Text _hapticsLabel;

        // Palette constants
        private static readonly Color BgDark = new Color(0.06f, 0.05f, 0.07f, 0.96f);
        private static readonly Color PanelDark = new Color(0.11f, 0.10f, 0.14f, 0.94f);
        private static readonly Color AccentCrimson = new Color(0.76f, 0.14f, 0.14f, 1f);
        private static readonly Color AccentGold = new Color(0.92f, 0.72f, 0.28f, 1f);
        private static readonly Color ParchmentText = new Color(0.95f, 0.92f, 0.85f, 1f);
        private static readonly Color MutedText = new Color(0.68f, 0.65f, 0.62f, 1f);

        public void Initialize(
            NetworkMatchController matchController,
            LocalTouchInput touchInput,
            CombatAudioController audioController)
        {
            _matchController = matchController;
            _touchInput = touchInput;
            _audioController = audioController;

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null)
                _font = Resources.GetBuiltinResource<Font>("Arial.ttf");

            EnsureEventSystem();
            BuildCanvasRoot();
            BuildMainMenuPanel();
            BuildLanLobbyPanel();
            BuildLoadoutPanel();
            BuildVersusIntroPanel();
            BuildFightHudPanel();
            BuildPausePanel();
            BuildSettingsPanel();

            _matchController.OnMatchStarted += () =>
            {
                _matchOverPanel?.SetActive(false);
                ShowScreen(CypherScreenState.VersusIntro);
                _vsIntroTimer = 1.4f;
            };

            _matchController.OnReturnedToLobby += () =>
            {
                _matchOverPanel?.SetActive(false);
                ShowScreen(CypherScreenState.LoadoutReady);
            };

            ShowScreen(CypherScreenState.MainMenu);
        }

        private void EnsureEventSystem()
        {
            if (FindObjectOfType<EventSystem>() == null)
            {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
#else
                var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
#endif
                esGo.transform.SetParent(transform, false);
            }
        }

        private void BuildCanvasRoot()
        {
            var canvasGo = new GameObject("CypherUGUI_Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            _canvas = canvasGo.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 100;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        private void BuildMainMenuPanel()
        {
            _mainMenuPanel = CreatePanel(_canvas.transform, "MainMenuPanel", BgDark);

            CreateText(_mainMenuPanel.transform, "SubHeader", "PROJECT CYPHER • ANDROID EDITION", 24, AccentGold, new Vector2(0f, 340f), new Vector2(900f, 40f));
            CreateText(_mainMenuPanel.transform, "TitleHeader", "SHADOW DUEL: LAN", 78, ParchmentText, new Vector2(0f, 265f), new Vector2(1200f, 95f));
            CreateText(_mainMenuPanel.transform, "Tagline", "Authentic SF2 Skeletal Silhouette Combat • Zero-Server Local Wi-Fi Multiplayer", 24, MutedText, new Vector2(0f, 195f), new Vector2(1100f, 40f));

            CreateMenuButton(_mainMenuPanel.transform, "BtnHostLan", "HOST LAN MATCH (DEVICE A)", new Vector2(0f, 75f), new Vector2(620f, 78f), AccentCrimson, () =>
            {
                _isPracticeMode = false;
                _matchController.StartAsHost("Dojo_Host");
                _matchController.SetLocalLoadout(_selectedWeapon, false);
                ShowScreen(CypherScreenState.LoadoutReady);
            });

            CreateMenuButton(_mainMenuPanel.transform, "BtnJoinLan", "JOIN LAN MATCH (DEVICE B)", new Vector2(0f, -20f), new Vector2(620f, 78f), new Color(0.18f, 0.36f, 0.58f, 1f), () =>
            {
                _isPracticeMode = false;
                _matchController.StartGuestDiscovery();
                ShowScreen(CypherScreenState.LanLobby);
            });

            CreateMenuButton(_mainMenuPanel.transform, "BtnSingleAi", "DOJO SPARRING (SOLO VS AI)", new Vector2(0f, -115f), new Vector2(620f, 78f), new Color(0.20f, 0.46f, 0.28f, 1f), () =>
            {
                _isPracticeMode = true;
                ShowScreen(CypherScreenState.LoadoutReady);
            });

            CreateMenuButton(_mainMenuPanel.transform, "BtnSettings", "SETTINGS & CONTROLS", new Vector2(-160f, -220f), new Vector2(300f, 66f), PanelDark, () =>
            {
                _previousScreenBeforeSettings = CypherScreenState.MainMenu;
                ShowScreen(CypherScreenState.Settings);
            });

            CreateMenuButton(_mainMenuPanel.transform, "BtnQuit", "EXIT TO ANDROID", new Vector2(160f, -220f), new Vector2(300f, 66f), PanelDark, Application.Quit);

            CreateText(_mainMenuPanel.transform, "FooterBuild", $"Build v1.0.0-FINAL • UDP Ports {MatchConfig.LanDiscoveryPort} (Discovery) / {MatchConfig.LanMatchPort} (Session) • 60Hz Deterministic Sim", 20, MutedText, new Vector2(0f, -470f), new Vector2(1400f, 36f));
        }

        private void BuildLanLobbyPanel()
        {
            _lanLobbyPanel = CreatePanel(_canvas.transform, "LanLobbyPanel", BgDark);

            CreateText(_lanLobbyPanel.transform, "LobbyTitle", "LOCAL WI-FI LOBBY — DISCOVER OR JOIN HOST", 44, AccentGold, new Vector2(0f, 430f), new Vector2(1300f, 60f));
            _localIpText = CreateText(_lanLobbyPanel.transform, "LocalIpText", "Device Local IP: Detecting...", 26, ParchmentText, new Vector2(0f, 370f), new Vector2(1000f, 40f));
            _lobbyStatusText = CreateText(_lanLobbyPanel.transform, "LobbyStatusText", "Scanning UDP Port 47777 on local Wi-Fi subnet...", 24, MutedText, new Vector2(0f, 325f), new Vector2(1100f, 40f));

            var listPanel = CreateCard(_lanLobbyPanel.transform, "HostListCard", new Vector2(-280f, 30f), new Vector2(760f, 440f));
            CreateText(listPanel.transform, "ListHeader", "DISCOVERED LAN HOSTS", 28, AccentGold, new Vector2(0f, 180f), new Vector2(700f, 40f));

            var listContainerGo = new GameObject("HostListContainer", typeof(RectTransform));
            listContainerGo.transform.SetParent(listPanel.transform, false);
            var listRt = listContainerGo.GetComponent<RectTransform>();
            listRt.anchorMin = new Vector2(0.5f, 0.5f);
            listRt.anchorMax = new Vector2(0.5f, 0.5f);
            listRt.sizeDelta = new Vector2(700f, 320f);
            listRt.anchoredPosition = new Vector2(0f, -20f);
            _hostListContainer = listContainerGo.transform;

            var manualCard = CreateCard(_lanLobbyPanel.transform, "ManualJoinCard", new Vector2(360f, 30f), new Vector2(460f, 440f));
            CreateText(manualCard.transform, "ManualTitle", "DIRECT IP FALLBACK", 28, AccentGold, new Vector2(0f, 175f), new Vector2(400f, 40f));
            CreateText(manualCard.transform, "ManualHint", "If router AP isolation blocks UDP broadcast, enter Host IP directly:", 21, MutedText, new Vector2(0f, 110f), new Vector2(400f, 65f));

            _manualIpInput = CreateInputField(manualCard.transform, "ManualIpField", "192.168.1.100", new Vector2(0f, 25f), new Vector2(380f, 64f));

            CreateMenuButton(manualCard.transform, "BtnConnectIp", $"CONNECT TO IP:{MatchConfig.LanMatchPort}", new Vector2(0f, -75f), new Vector2(380f, 70f), AccentCrimson, () =>
            {
                string ip = _manualIpInput != null ? _manualIpInput.text.Trim() : "192.168.1.100";
                if (!IPAddress.TryParse(ip, out _))
                {
                    if (_lobbyStatusText != null)
                        _lobbyStatusText.text = $"Status: Invalid IPv4 address '{ip}'. Example: 192.168.1.100";
                    return;
                }
                if (_matchController.StartAsGuest(ip, MatchConfig.LanMatchPort))
                {
                    _matchController.SetLocalLoadout(_selectedWeapon, false);
                    ShowScreen(CypherScreenState.LoadoutReady);
                }
            });

            CreateMenuButton(_lanLobbyPanel.transform, "BtnLobbyBack", "◀ BACK TO MAIN MENU", new Vector2(0f, -380f), new Vector2(420f, 68f), PanelDark, () =>
            {
                _matchController.ShutdownNetwork();
                ShowScreen(CypherScreenState.MainMenu);
            });
        }

        private void BuildLoadoutPanel()
        {
            _loadoutPanel = CreatePanel(_canvas.transform, "LoadoutPanel", BgDark);

            CreateText(_loadoutPanel.transform, "LoadoutTitle", "DOJO ARMORY & FIGHTER READY-UP", 46, AccentGold, new Vector2(0f, 430f), new Vector2(1300f, 60f));
            _loadoutRoleText = CreateText(_loadoutPanel.transform, "LoadoutRole", "Select Weapon Stance & Confirm Ready", 26, MutedText, new Vector2(0f, 375f), new Vector2(1200f, 40f));

            var weaponRow = CreateCard(_loadoutPanel.transform, "WeaponRowCard", new Vector2(0f, 145f), new Vector2(1420f, 340f));
            CreateText(weaponRow.transform, "ChooseWeaponHdr", "SELECT MARTIAL ARTS WEAPON CLASS", 26, AccentGold, new Vector2(0f, 130f), new Vector2(900f, 36f));

            CreateWeaponSelectCard(weaponRow.transform, WeaponType.Unarmed, "UNARMED ARTS", "Fast Fists & Sweeps\nRange: 1.0x • Speed: High", new Vector2(-440f, -15f));
            CreateWeaponSelectCard(weaponRow.transform, WeaponType.Katana, "KATANA BLADE", "Long-Reach Crimson Slashes\nRange: 1.35x • Bleed/Crit", new Vector2(0f, -15f));
            CreateWeaponSelectCard(weaponRow.transform, WeaponType.Nunchaku, "DUAL NUNCHAKU", "75-Node Multi-Hit Flurries\nRange: 1.15x • Combo Master", new Vector2(440f, -15f));

            var p1Card = CreateCard(_loadoutPanel.transform, "P1StatusCard", new Vector2(-360f, -150f), new Vector2(660f, 170f));
            _p1LoadoutSummaryText = CreateText(p1Card.transform, "P1Summary", "PLAYER 1 (HOST)\nWeapon: Katana\nStatus: READY", 26, ParchmentText, Vector2.zero, new Vector2(600f, 140f));

            var p2Card = CreateCard(_loadoutPanel.transform, "P2StatusCard", new Vector2(360f, -150f), new Vector2(660f, 170f));
            _p2LoadoutSummaryText = CreateText(p2Card.transform, "P2Summary", "PLAYER 2 (GUEST / AI)\nWeapon: Nunchaku\nStatus: WAITING", 26, ParchmentText, Vector2.zero, new Vector2(600f, 140f));

            var readyBtn = CreateMenuButton(_loadoutPanel.transform, "BtnToggleReady", "MARK READY", new Vector2(-240f, -365f), new Vector2(420f, 76f), AccentCrimson, () =>
            {
                if (_isPracticeMode)
                {
                    StartSinglePlayerTransition();
                }
                else
                {
                    bool currentlyReady = _matchController.Role == NetworkRole.Host ? _matchController.HostReady : _matchController.GuestReady;
                    _matchController.SetLocalLoadout(_selectedWeapon, !currentlyReady);
                }
            });
            _readyButtonImage = readyBtn.GetComponent<Image>();
            _readyButtonLabel = readyBtn.GetComponentInChildren<Text>();

            _startMatchHostBtn = CreateMenuButton(_loadoutPanel.transform, "BtnHostLaunch", "START DUEL NOW ▶", new Vector2(240f, -365f), new Vector2(420f, 76f), new Color(0.20f, 0.52f, 0.28f, 1f), () =>
            {
                if (_isPracticeMode)
                {
                    StartSinglePlayerTransition();
                }
                else if (_matchController.Role == NetworkRole.Host)
                {
                    _matchController.SetLocalLoadout(_selectedWeapon, true);
                    _matchController.ForceHostStartMatch();
                }
            });

            _retryConnectBtn = CreateMenuButton(_loadoutPanel.transform, "BtnRetryConnect", "RETRY CONNECT", new Vector2(240f, -365f), new Vector2(420f, 76f), new Color(0.18f, 0.36f, 0.58f, 1f), () =>
            {
                _matchController.RetryConnectAsGuest();
                _matchController.SetLocalLoadout(_selectedWeapon, false);
            });
            _retryConnectBtn.gameObject.SetActive(false);

            CreateMenuButton(_loadoutPanel.transform, "BtnLoadoutBack", "◀ CANCEL / LEAVE", new Vector2(0f, -460f), new Vector2(340f, 56f), PanelDark, () =>
            {
                _matchController.ShutdownNetwork();
                ShowScreen(CypherScreenState.MainMenu);
            });
        }

        private void CreateWeaponSelectCard(Transform parent, WeaponType type, string title, string desc, Vector2 pos)
        {
            var card = CreateCard(parent, $"WeaponCard_{type}", pos, new Vector2(410f, 220f));
            _weaponCardOutlines[type] = card.GetComponent<Outline>();

            string iconRes = type == WeaponType.Katana
                ? "SF2/768/image/ut_items/icon/weapon_katana"
                : (type == WeaponType.Nunchaku ? "SF2/768/image/ut_items/icon/weapon_nunchaku" : null);
            Texture2D iconTex = !string.IsNullOrEmpty(iconRes) ? Resources.Load<Texture2D>(iconRes) : null;

            CreateText(card.transform, "WTitle", title, 26, AccentGold, new Vector2(0f, 74f), new Vector2(380f, 36f));

            if (iconTex != null)
            {
                var iconGo = new GameObject("WIcon", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                iconGo.transform.SetParent(card.transform, false);
                var iconRt = iconGo.GetComponent<RectTransform>();
                iconRt.anchorMin = new Vector2(0.5f, 0.5f);
                iconRt.anchorMax = new Vector2(0.5f, 0.5f);
                iconRt.anchoredPosition = new Vector2(0f, 24f);
                iconRt.sizeDelta = new Vector2(140f, 54f);
                var iconImg = iconGo.GetComponent<Image>();
                iconImg.sprite = Sprite.Create(iconTex, new Rect(0f, 0f, iconTex.width, iconTex.height), new Vector2(0.5f, 0.5f));
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                CreateText(card.transform, "WDesc", desc, 19, ParchmentText, new Vector2(0f, -18f), new Vector2(380f, 48f));
            }
            else
            {
                CreateText(card.transform, "WDesc", desc, 21, ParchmentText, new Vector2(0f, 10f), new Vector2(380f, 70f));
            }

            CreateMenuButton(card.transform, $"BtnSelect_{type}", $"EQUIP {type.ToString().ToUpper()}", new Vector2(0f, -72f), new Vector2(340f, 52f), AccentCrimson, () =>
            {
                _selectedWeapon = type;
                if (!_isPracticeMode)
                {
                    bool ready = _matchController.Role == NetworkRole.Host ? _matchController.HostReady : _matchController.GuestReady;
                    _matchController.SetLocalLoadout(_selectedWeapon, ready);
                }
                var wDef = WeaponCatalog.Get(type);
                _audioController?.PlaySwingKey(wDef.SwingSfxKey);
            });
        }

        private void BuildVersusIntroPanel()
        {
            _vsIntroPanel = CreatePanel(_canvas.transform, "VersusIntroPanel", new Color(0.04f, 0.03f, 0.05f, 0.92f));
            CreateText(_vsIntroPanel.transform, "ArenaLabel", "ARENA: TRADITIONAL WOODEN DOJO", 28, AccentGold, new Vector2(0f, 320f), new Vector2(900f, 44f));
            _vsP1Text = CreateText(_vsIntroPanel.transform, "VsP1", "SHADOW WARRIOR I\n[KATANA]", 46, ParchmentText, new Vector2(-460f, 40f), new Vector2(680f, 160f));
            CreateText(_vsIntroPanel.transform, "VsCenter", "VS", 96, AccentCrimson, new Vector2(0f, 40f), new Vector2(260f, 140f));
            _vsP2Text = CreateText(_vsIntroPanel.transform, "VsP2", "SHADOW WARRIOR II\n[NUNCHAKU]", 46, ParchmentText, new Vector2(460f, 40f), new Vector2(680f, 160f));
            CreateText(_vsIntroPanel.transform, "VsSub", "BEST OF 3 ROUNDS • 99 SECONDS • PREPARE TO STRIKE", 26, MutedText, new Vector2(0f, -260f), new Vector2(1000f, 44f));
        }

        private void BuildFightHudPanel()
        {
            _fightHudPanel = CreatePanel(_canvas.transform, "FightHudPanel", new Color(0f, 0f, 0f, 0f));

            var p1BarBg = CreateCard(_fightHudPanel.transform, "P1HealthBg", new Vector2(-480f, 465f), new Vector2(680f, 44f));
            _p1HealthFill = CreateFillBar(p1BarBg.transform, "P1HealthFill", new Color(0.84f, 0.16f, 0.16f, 1f), true);
            _p1NameLabel = CreateText(_fightHudPanel.transform, "P1Name", "SHADOW P1 [KATANA]", 24, ParchmentText, new Vector2(-600f, 418f), new Vector2(440f, 34f), TextAnchor.MiddleLeft);

            var p2BarBg = CreateCard(_fightHudPanel.transform, "P2HealthBg", new Vector2(480f, 465f), new Vector2(680f, 44f));
            _p2HealthFill = CreateFillBar(p2BarBg.transform, "P2HealthFill", new Color(0.88f, 0.48f, 0.12f, 1f), false);
            _p2NameLabel = CreateText(_fightHudPanel.transform, "P2Name", "SHADOW P2 [NUNCHAKU]", 24, ParchmentText, new Vector2(600f, 418f), new Vector2(440f, 34f), TextAnchor.MiddleRight);

            for (int i = 0; i < 2; i++)
            {
                _p1RoundDots[i] = CreateRoundDot(_fightHudPanel.transform, $"P1Dot_{i}", new Vector2(-180f - i * 38f, 418f));
                _p2RoundDots[i] = CreateRoundDot(_fightHudPanel.transform, $"P2Dot_{i}", new Vector2(180f + i * 38f, 418f));
            }

            var timerCard = CreateCard(_fightHudPanel.transform, "TimerBadge", new Vector2(0f, 458f), new Vector2(150f, 88f));
            _timerLabel = CreateText(timerCard.transform, "TimerText", "99", 52, AccentGold, Vector2.zero, new Vector2(140f, 80f));

            CreateMenuButton(_fightHudPanel.transform, "BtnPause", "❚❚", new Vector2(895f, 465f), new Vector2(76f, 64f), PanelDark, () =>
            {
                _matchController.IsPaused = true;
                ShowScreen(CypherScreenState.Paused);
            });

            _p1ComboLabel = CreateText(_fightHudPanel.transform, "P1Combo", "", 40, AccentGold, new Vector2(-660f, 290f), new Vector2(420f, 60f), TextAnchor.MiddleLeft);
            _p2ComboLabel = CreateText(_fightHudPanel.transform, "P2Combo", "", 40, AccentGold, new Vector2(660f, 290f), new Vector2(420f, 60f), TextAnchor.MiddleRight);

            _roundBannerLabel = CreateText(_fightHudPanel.transform, "RoundBanner", "", 68, AccentGold, new Vector2(0f, 150f), new Vector2(1200f, 110f));
            _netTelemetryLabel = CreateText(_fightHudPanel.transform, "NetTelemetry", "", 19, MutedText, new Vector2(0f, 392f), new Vector2(600f, 28f));

            var tcGo = new GameObject("TouchControlsOverlay", typeof(RectTransform), typeof(TouchControlsCanvas));
            tcGo.transform.SetParent(_fightHudPanel.transform, false);
            var tcRt = tcGo.GetComponent<RectTransform>();
            tcRt.anchorMin = Vector2.zero;
            tcRt.anchorMax = Vector2.one;
            tcRt.offsetMin = Vector2.zero;
            tcRt.offsetMax = Vector2.zero;
            _touchControlsCanvas = tcGo.GetComponent<TouchControlsCanvas>();
            _touchControlsCanvas.BuildControls(tcGo.transform, _touchInput, _font);

            _matchOverPanel = CreateCard(_fightHudPanel.transform, "MatchOverModal", new Vector2(0f, 40f), new Vector2(780f, 430f));
            _matchWinnerTitle = CreateText(_matchOverPanel.transform, "WinnerTitle", "PLAYER 1 WINS!", 54, AccentGold, new Vector2(0f, 125f), new Vector2(720f, 70f));
            _matchSubTitle = CreateText(_matchOverPanel.transform, "WinnerSub", "VICTORY BY KNOCKOUT", 26, ParchmentText, new Vector2(0f, 55f), new Vector2(680f, 42f));

            _btnRematch = CreateMenuButton(_matchOverPanel.transform, "BtnRematch", "INSTANT REMATCH", new Vector2(0f, -35f), new Vector2(440f, 70f), AccentCrimson, () =>
            {
                _matchController.RequestRematch();
            });

            _btnRetryReconnect = CreateMenuButton(_matchOverPanel.transform, "BtnRetryReconnect", "RETRY / RETURN TO LOBBY", new Vector2(0f, -35f), new Vector2(440f, 70f), new Color(0.18f, 0.36f, 0.58f, 1f), () =>
            {
                if (_matchController.Role == NetworkRole.Guest)
                {
                    _matchController.RetryConnectAsGuest();
                    ShowScreen(CypherScreenState.LoadoutReady);
                }
                else
                {
                    _matchController.ReturnToLobby();
                }
            });
            _btnRetryReconnect.gameObject.SetActive(false);

            _btnChangeLoadout = CreateMenuButton(_matchOverPanel.transform, "BtnChangeLoadout", "CHANGE WEAPON / LOADOUT", new Vector2(-180f, -135f), new Vector2(340f, 62f), PanelDark, () =>
            {
                _matchController.ReturnToLobby();
            });

            CreateMenuButton(_matchOverPanel.transform, "BtnExitMainMenu", "MAIN MENU", new Vector2(180f, -135f), new Vector2(340f, 62f), PanelDark, () =>
            {
                _matchController.ShutdownNetwork();
                ShowScreen(CypherScreenState.MainMenu);
            });
            _matchOverPanel.SetActive(false);
        }

        private void BuildPausePanel()
        {
            _pausePanel = CreatePanel(_canvas.transform, "PausePanel", new Color(0.04f, 0.04f, 0.06f, 0.88f));
            var modal = CreateCard(_pausePanel.transform, "PauseCard", Vector2.zero, new Vector2(680f, 540f));
            CreateText(modal.transform, "PauseHdr", "MATCH MENU", 48, AccentGold, new Vector2(0f, 200f), new Vector2(600f, 60f));
            _pauseNoticeLabel = CreateText(modal.transform, "PauseNotice", "", 22, MutedText, new Vector2(0f, 145f), new Vector2(620f, 36f));

            CreateMenuButton(modal.transform, "BtnResume", "RESUME FIGHT", new Vector2(0f, 75f), new Vector2(460f, 70f), AccentCrimson, () =>
            {
                _matchController.IsPaused = false;
                ShowScreen(CypherScreenState.Fighting);
            });

            CreateMenuButton(modal.transform, "BtnPauseSettings", "AUDIO & TOUCH SETTINGS", new Vector2(0f, -15f), new Vector2(460f, 70f), PanelDark, () =>
            {
                _previousScreenBeforeSettings = CypherScreenState.Paused;
                ShowScreen(CypherScreenState.Settings);
            });

            _btnPauseRestart = CreateMenuButton(modal.transform, "BtnPauseRestart", "RESTART MATCH", new Vector2(0f, -105f), new Vector2(460f, 70f), PanelDark, () =>
            {
                _matchController.IsPaused = false;
                _matchController.RequestRematch();
                ShowScreen(CypherScreenState.Fighting);
            });

            CreateMenuButton(modal.transform, "BtnPauseQuit", "LEAVE TO MAIN MENU", new Vector2(0f, -195f), new Vector2(460f, 70f), PanelDark, () =>
            {
                _matchController.IsPaused = false;
                _matchController.ShutdownNetwork();
                ShowScreen(CypherScreenState.MainMenu);
            });
        }

        private void BuildSettingsPanel()
        {
            _settingsPanel = CreatePanel(_canvas.transform, "SettingsPanel", BgDark);
            var card = CreateCard(_settingsPanel.transform, "SettingsCard", Vector2.zero, new Vector2(960f, 680f));
            CreateText(card.transform, "SettingsTitle", "SETTINGS — AUDIO, HAPTICS & TOUCH CONTROLS", 38, AccentGold, new Vector2(0f, 265f), new Vector2(880f, 52f));

            _masterVolLabel = CreateText(card.transform, "MasterVolLbl", "", 28, ParchmentText, new Vector2(-160f, 150f), new Vector2(480f, 44f), TextAnchor.MiddleLeft);
            CreateMenuButton(card.transform, "MasterMinus", "−", new Vector2(180f, 150f), new Vector2(80f, 56f), PanelDark, () => { CypherSettings.MasterVolume -= 0.1f; RefreshSettingsLabels(); });
            CreateMenuButton(card.transform, "MasterPlus", "+", new Vector2(280f, 150f), new Vector2(80f, 56f), AccentCrimson, () => { CypherSettings.MasterVolume += 0.1f; RefreshSettingsLabels(); });

            _sfxVolLabel = CreateText(card.transform, "SfxVolLbl", "", 28, ParchmentText, new Vector2(-160f, 65f), new Vector2(480f, 44f), TextAnchor.MiddleLeft);
            CreateMenuButton(card.transform, "SfxMinus", "−", new Vector2(180f, 65f), new Vector2(80f, 56f), PanelDark, () => { CypherSettings.SfxVolume -= 0.1f; RefreshSettingsLabels(); _audioController?.PlaySound("hit1", 0.8f); });
            CreateMenuButton(card.transform, "SfxPlus", "+", new Vector2(280f, 65f), new Vector2(80f, 56f), AccentCrimson, () => { CypherSettings.SfxVolume += 0.1f; RefreshSettingsLabels(); _audioController?.PlaySound("hit1", 0.8f); });

            _btnScaleLabel = CreateText(card.transform, "BtnScaleLbl", "", 28, ParchmentText, new Vector2(-160f, -20f), new Vector2(480f, 44f), TextAnchor.MiddleLeft);
            CreateMenuButton(card.transform, "ScaleMinus", "−", new Vector2(180f, -20f), new Vector2(80f, 56f), PanelDark, () => { CypherSettings.TouchButtonScale -= 0.1f; _touchControlsCanvas?.ApplyScale(); RefreshSettingsLabels(); });
            CreateMenuButton(card.transform, "ScalePlus", "+", new Vector2(280f, -20f), new Vector2(80f, 56f), AccentCrimson, () => { CypherSettings.TouchButtonScale += 0.1f; _touchControlsCanvas?.ApplyScale(); RefreshSettingsLabels(); });

            _hapticsLabel = CreateText(card.transform, "HapticsLbl", "", 28, ParchmentText, new Vector2(-160f, -105f), new Vector2(480f, 44f), TextAnchor.MiddleLeft);
            CreateMenuButton(card.transform, "BtnToggleHaptics", "TOGGLE", new Vector2(230f, -105f), new Vector2(180f, 56f), AccentCrimson, () => { CypherSettings.HapticsEnabled = !CypherSettings.HapticsEnabled; RefreshSettingsLabels(); });

            CreateMenuButton(card.transform, "BtnSettingsBack", "SAVE & RETURN", new Vector2(0f, -245f), new Vector2(420f, 68f), AccentCrimson, () =>
            {
                ShowScreen(_previousScreenBeforeSettings);
            });

            RefreshSettingsLabels();
        }

        private void RefreshSettingsLabels()
        {
            if (_masterVolLabel != null)
                _masterVolLabel.text = $"Master Volume: {Mathf.RoundToInt(CypherSettings.MasterVolume * 100f)}%";
            if (_sfxVolLabel != null)
                _sfxVolLabel.text = $"Combat SFX Volume: {Mathf.RoundToInt(CypherSettings.SfxVolume * 100f)}%";
            if (_btnScaleLabel != null)
                _btnScaleLabel.text = $"Touch Control Size: {Mathf.RoundToInt(CypherSettings.TouchButtonScale * 100f)}%";
            if (_hapticsLabel != null)
                _hapticsLabel.text = $"Android Vibration / Haptics: {(CypherSettings.HapticsEnabled ? "ON" : "OFF")}";
        }

        private void StartSinglePlayerTransition()
        {
            WeaponType aiWeapon = _selectedWeapon == WeaponType.Katana ? WeaponType.Nunchaku : WeaponType.Katana;
            _matchController.StartSinglePlayer(_selectedWeapon, aiWeapon);
        }

        public void ShowScreen(CypherScreenState nextState)
        {
            if (nextState != CypherScreenState.Fighting)
                _touchControlsCanvas?.ResetTouchState();

            if (nextState != CypherScreenState.Fighting && nextState != CypherScreenState.Paused)
                _matchOverPanel?.SetActive(false);

            if (_matchController != null)
            {
                if (nextState == CypherScreenState.Paused)
                    _matchController.IsPaused = true;
                else if (nextState != CypherScreenState.Settings)
                    _matchController.IsPaused = false;
            }

            _screenState = nextState;
            _mainMenuPanel.SetActive(nextState == CypherScreenState.MainMenu);
            _lanLobbyPanel.SetActive(nextState == CypherScreenState.LanLobby);
            _loadoutPanel.SetActive(nextState == CypherScreenState.LoadoutReady);
            _vsIntroPanel.SetActive(nextState == CypherScreenState.VersusIntro);
            _fightHudPanel.SetActive(nextState == CypherScreenState.Fighting || nextState == CypherScreenState.Paused);
            _pausePanel.SetActive(nextState == CypherScreenState.Paused);
            _settingsPanel.SetActive(nextState == CypherScreenState.Settings);

            if (nextState == CypherScreenState.Paused && _matchController != null)
            {
                bool isSolo = _matchController.Role == NetworkRole.SinglePlayer;
                if (_btnPauseRestart != null) _btnPauseRestart.gameObject.SetActive(isSolo);
                if (_pauseNoticeLabel != null)
                    _pauseNoticeLabel.text = isSolo ? "SOLO SIMULATION PAUSED" : "LAN MULTIPLAYER: MATCH RUNS LIVE";
            }
        }

        private void Update()
        {
            if (_matchController == null)
                return;

            if (_screenState == CypherScreenState.LanLobby)
            {
                UpdateLanLobbyUI();
            }
            else if (_screenState == CypherScreenState.LoadoutReady)
            {
                UpdateLoadoutUI();
            }
            else if (_screenState == CypherScreenState.VersusIntro)
            {
                UpdateVersusIntroUI();
            }
            else if (_screenState == CypherScreenState.Fighting || _screenState == CypherScreenState.Paused)
            {
                UpdateFightHudUI();
            }
        }

        private void UpdateLanLobbyUI()
        {
            _localIpText.text = $"Your Android Local IP: {LanDiscoveryService.GetLocalIPv4()}";
            _lobbyStatusText.text = $"Status: {_matchController.StatusMessage}";

            _hostListRefreshTimer -= Time.unscaledDeltaTime;
            if (_hostListRefreshTimer <= 0f)
            {
                _hostListRefreshTimer = 0.75f;
                RebuildDiscoveredHostsList();
            }
        }

        private void RebuildDiscoveredHostsList()
        {
            for (int i = _hostListContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_hostListContainer.GetChild(i).gameObject);
            }

            var hostsDict = _matchController.Discovery.Hosts;
            if (hostsDict.Count == 0)
            {
                CreateText(_hostListContainer, "NoHostsMsg", $"Searching local Wi-Fi for Host broadcasts (UDP {MatchConfig.LanDiscoveryPort})...\nEnsure both phones are on the same Wi-Fi or Hotspot.", 22, MutedText, Vector2.zero, new Vector2(660f, 120f));
                return;
            }

            int idx = 0;
            foreach (var kv in hostsDict)
            {
                if (idx >= 4) break;
                DiscoveredHost h = kv.Value;
                float yPos = 105f - idx * 74f;
                CreateMenuButton(_hostListContainer, $"HostEntry_{idx}", $"JOIN {h.HostName} ({h.IpAddress}:{h.MatchPort})", new Vector2(0f, yPos), new Vector2(650f, 62f), new Color(0.20f, 0.46f, 0.28f, 1f), () =>
                {
                    if (_matchController.StartAsGuest(h.IpAddress, h.MatchPort))
                    {
                        _matchController.SetLocalLoadout(_selectedWeapon, false);
                        ShowScreen(CypherScreenState.LoadoutReady);
                    }
                });
                idx++;
            }
        }

        private void UpdateLoadoutUI()
        {
            foreach (var kv in _weaponCardOutlines)
            {
                bool selected = kv.Key == _selectedWeapon;
                kv.Value.effectColor = selected ? AccentGold : new Color(0.92f, 0.72f, 0.28f, 0.28f);
                kv.Value.effectDistance = selected ? new Vector2(4f, -4f) : new Vector2(2f, -2f);
            }

            if (_isPracticeMode)
            {
                _loadoutRoleText.text = "MODE: SOLO DOJO SPARRING VS AI • CHOOSE YOUR WEAPON";
                WeaponType aiWep = _selectedWeapon == WeaponType.Katana ? WeaponType.Nunchaku : WeaponType.Katana;
                _p1LoadoutSummaryText.text = $"PLAYER 1 (YOU)\nWeapon: {_selectedWeapon.ToString().ToUpper()}\nStatus: READY";
                _p2LoadoutSummaryText.text = $"DOJO MASTER (AI)\nWeapon: {aiWep.ToString().ToUpper()}\nStatus: READY";
                _readyButtonLabel.text = "FIGHT NOW ▶";
                _startMatchHostBtn.gameObject.SetActive(true);
                _retryConnectBtn.gameObject.SetActive(false);
            }
            else
            {
                bool isHost = _matchController.Role == NetworkRole.Host;
                _loadoutRoleText.text = $"LAN ROLE: {_matchController.Role.ToString().ToUpper()} • {_matchController.StatusMessage}";
                _p1LoadoutSummaryText.text = $"PLAYER 1 (HOST{(isHost ? " • YOU" : "")})\nWeapon: {_matchController.HostWeapon.ToString().ToUpper()}\nStatus: {(_matchController.HostReady ? "READY" : "SELECTING")}";
                _p2LoadoutSummaryText.text = $"PLAYER 2 (GUEST{(!isHost ? " • YOU" : "")})\nWeapon: {_matchController.GuestWeapon.ToString().ToUpper()}\nStatus: {(_matchController.IsConnected ? (_matchController.GuestReady ? "READY" : "SELECTING") : "WAITING FOR CONNECTION")}";

                bool localReady = isHost ? _matchController.HostReady : _matchController.GuestReady;
                _readyButtonLabel.text = localReady ? "READY CONFIRMED ✓" : "MARK READY";
                _readyButtonImage.color = localReady ? new Color(0.20f, 0.52f, 0.28f, 1f) : AccentCrimson;
                _startMatchHostBtn.gameObject.SetActive(isHost && _matchController.IsConnected);
                _retryConnectBtn.gameObject.SetActive(!isHost && !_matchController.IsConnected && _matchController.ConnectTimedOut);
            }
        }

        private void UpdateVersusIntroUI()
        {
            _vsP1Text.text = $"SHADOW WARRIOR I\n[{_matchController.HostWeapon.ToString().ToUpper()}]";
            _vsP2Text.text = $"SHADOW WARRIOR II\n[{_matchController.GuestWeapon.ToString().ToUpper()}]";

            _vsIntroTimer -= Time.unscaledDeltaTime;
            if (_vsIntroTimer <= 0f)
            {
                ShowScreen(CypherScreenState.Fighting);
            }
        }

        private void UpdateFightHudUI()
        {
            CombatSimulation sim = _matchController.Simulation;
            RoundManager rm = _matchController.Rounds;
            if (sim == null || rm == null)
                return;

            FighterState f0 = sim.Fighters[0];
            FighterState f1 = sim.Fighters[1];

            float h0 = Mathf.Clamp01(f0.Health / f0.MaxHealth);
            float h1 = Mathf.Clamp01(f1.Health / f1.MaxHealth);

            _p1HealthFill.rectTransform.localScale = new Vector3(h0, 1f, 1f);
            _p2HealthFill.rectTransform.localScale = new Vector3(h1, 1f, 1f);

            bool isHostOrSolo = _matchController.Role != NetworkRole.Guest;
            _p1NameLabel.text = $"P1{(isHostOrSolo ? " (YOU)" : "")} • {f0.EquippedWeapon.ToString().ToUpper()}";
            _p2NameLabel.text = $"{(_matchController.Role == NetworkRole.SinglePlayer ? "AI" : (_matchController.Role == NetworkRole.Guest ? "P2 (YOU)" : "P2"))} • {f1.EquippedWeapon.ToString().ToUpper()}";

            _timerLabel.text = Mathf.CeilToInt(rm.RoundTimer).ToString("00");

            for (int i = 0; i < 2; i++)
            {
                _p1RoundDots[i].color = i < f0.RoundsWon ? AccentGold : new Color(0.25f, 0.25f, 0.28f, 0.8f);
                _p2RoundDots[i].color = i < f1.RoundsWon ? AccentGold : new Color(0.25f, 0.25f, 0.28f, 0.8f);
            }

            _p1ComboLabel.text = f0.ComboCount >= 2 ? $"{f0.ComboCount} HIT COMBO!" : "";
            _p2ComboLabel.text = f1.ComboCount >= 2 ? $"{f1.ComboCount} HIT COMBO!" : "";

            if (rm.Phase == MatchPhase.RoundIntro)
                _roundBannerLabel.text = $"ROUND {rm.CurrentRound}\nFIGHT!";
            else if (rm.Phase == MatchPhase.RoundEnd)
            {
                if (!f0.IsAlive && !f1.IsAlive) _roundBannerLabel.text = "DOUBLE K.O.";
                else if (!f0.IsAlive || !f1.IsAlive) _roundBannerLabel.text = "K. O.";
                else _roundBannerLabel.text = rm.LastRoundWinner < 0 ? "DRAW" : "TIME OVER";
            }
            else
                _roundBannerLabel.text = "";

            if (_matchController.Role == NetworkRole.SinglePlayer)
                _netTelemetryLabel.text = $"MODE: OFFLINE DOJO SPARRING • 60Hz TICK {sim.CurrentTick}";
            else
                _netTelemetryLabel.text = $"LAN {_matchController.Role.ToString().ToUpper()} • TICK {sim.CurrentTick} • {(_matchController.IsConnected ? "CONNECTED" : "DISCONNECTED")}";

            if (rm.Phase == MatchPhase.MatchEnd)
            {
                if (_screenState == CypherScreenState.Paused)
                    ShowScreen(CypherScreenState.Fighting);
                _matchOverPanel.SetActive(true);
                _btnRematch.gameObject.SetActive(true);
                _btnChangeLoadout.gameObject.SetActive(true);
                _btnRetryReconnect.gameObject.SetActive(false);

                bool localWon = (_matchController.Role == NetworkRole.Guest && rm.MatchWinner == 1) ||
                                (_matchController.Role != NetworkRole.Guest && rm.MatchWinner == 0);
                _matchWinnerTitle.text = rm.MatchWinner == 0
                    ? (localWon ? "VICTORY! (PLAYER 1)" : "DEFEAT (PLAYER 1 WINS)")
                    : (localWon ? "VICTORY! (PLAYER 2)" : "DEFEAT (PLAYER 2 WINS)");
                _matchSubTitle.text = $"FINAL SCORE: {f0.RoundsWon} - {f1.RoundsWon} • {(!f0.IsAlive || !f1.IsAlive ? "BY KNOCKOUT" : "BY DECISION")}";
            }
            else if (rm.Phase == MatchPhase.PausedDisconnect)
            {
                if (_screenState == CypherScreenState.Paused)
                    ShowScreen(CypherScreenState.Fighting);
                _matchOverPanel.SetActive(true);
                _btnRematch.gameObject.SetActive(false);
                _btnChangeLoadout.gameObject.SetActive(false);
                _btnRetryReconnect.gameObject.SetActive(true);
                _matchWinnerTitle.text = "CONNECTION LOST";
                _matchSubTitle.text = _matchController.StatusMessage;
            }
            else
            {
                _matchOverPanel.SetActive(false);
            }
        }

        // --- UI Factory Helpers ---

        private GameObject CreatePanel(Transform parent, string name, Color bgColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = bgColor.a > 0.05f;
            return go;
        }

        private GameObject CreateCard(Transform parent, string name, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Outline));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.color = PanelDark;

            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0.92f, 0.72f, 0.28f, 0.35f);
            outline.effectDistance = new Vector2(2f, -2f);
            return go;
        }

        private Text CreateText(Transform parent, string name, string content, int fontSize, Color color, Vector2 anchoredPos, Vector2 size, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var txt = go.GetComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.color = color;
            txt.alignment = align;
            txt.raycastTarget = false;
            return txt;
        }

        private Button CreateMenuButton(Transform parent, string name, string label, Vector2 anchoredPos, Vector2 size, Color bgColor, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(Outline));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.color = bgColor;

            var outline = go.GetComponent<Outline>();
            outline.effectColor = new Color(0.95f, 0.78f, 0.40f, 0.55f);
            outline.effectDistance = new Vector2(2f, -2f);

            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() =>
            {
                _audioController?.PlaySound("swish1", 0.45f);
                onClick?.Invoke();
            });

            CreateText(go.transform, "BtnText", label, 24, ParchmentText, Vector2.zero, size);
            return btn;
        }

        private InputField CreateInputField(Transform parent, string name, string defaultText, Vector2 anchoredPos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(InputField), typeof(Outline));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;

            var img = go.GetComponent<Image>();
            img.color = new Color(0.05f, 0.05f, 0.07f, 1f);

            var txt = CreateText(go.transform, "InputText", defaultText, 26, ParchmentText, Vector2.zero, size - new Vector2(24f, 12f));
            txt.raycastTarget = true;

            var input = go.GetComponent<InputField>();
            input.textComponent = txt;
            input.text = defaultText;
            return input;
        }

        private Image CreateFillBar(Transform parent, string name, Color color, bool leftToRight)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(4f, 4f);
            rt.offsetMax = new Vector2(-4f, -4f);
            rt.pivot = new Vector2(leftToRight ? 0f : 1f, 0.5f);

            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private Image CreateRoundDot(Transform parent, string name, Vector2 anchoredPos)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(24f, 24f);

            var img = go.GetComponent<Image>();
            img.color = new Color(0.25f, 0.25f, 0.28f, 0.8f);
            img.raycastTarget = false;
            return img;
        }
    }
}
