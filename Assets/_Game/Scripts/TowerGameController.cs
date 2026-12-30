using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

namespace TowerTrials
{
    public sealed class TowerGameController : MonoBehaviour
    {
        [SerializeField] private CampaignConfig campaign;
        [SerializeField] private Camera gameCamera;
        [SerializeField, Range(15, 100)] private float swipeThreshold = 48;
        [SerializeField, Range(0.1f, 1)] private float attackDuration = 0.26f;
        [SerializeField, Range(0, 1)] private float feedbackIntensity = 0.7f;
        [SerializeField, Range(0, 0.4f)] private float feedbackVolume = 0.16f;
        [SerializeField, Range(12, 50)] private float towerFallGravity = 28;
        [SerializeField, Range(15, 60)] private float characterFacingAngle = 38;
        private const string SaveKey = "TowerTrials.Run.v1";
        private const float FloorY = 0.7f, RoomHeight = 1.65f, ActiveX = 1.05f, HomeX = -2.55f;
        private static readonly Color Gold = GameUiTheme.Brass;
        private static readonly Color Ink = new Color(0.035f, 0.09f, 0.095f, 0.97f);
        private static readonly Color Paper = GameUiTheme.Parchment;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private Transform presentation, hero;
        private RectTransform canvasRect, safeArea, resultPanel;
        private RectTransform pausePanel, pauseCard;
        private RectTransform resultCard;
        private TMP_Text powerLabel, resultTitle, resultDetail, gainLabel;
        private RectTransform gainRect;
        private CanvasGroup gainGroup;
        private int fightingRoom = -1;
        private TMP_Text reviveDetail, reviveStatus, aimHint;
        private SwipeAttackInput attackInput;
        private TMP_Text surgeLabel, contractText, towerLabel;
        private GameButton surgeButton, retryNow;
        private readonly List<GameUiShape> progressCrowns = new List<GameUiShape>();
        private bool surgeArmed, offerTraining;
        private RectTransform battleOrders;
        private readonly List<GameUiShape> resultCrowns = new List<GameUiShape>();
        private int crownReward;
        private static readonly Color GuardRed = new Color32(137, 36, 44, 255);
        private static readonly Color VictoryGreen = new Color32(136, 234, 184, 255);
        private int selectedRoom = -1;
        internal float TapSlop => swipeThreshold * Screen.width / 2160f;
        public bool CanAim => !preview && !paused && !busy && Run != null && !Run.Failed && !Run.Complete;
        private GameButton reviveButton;
        private RewardedContinueTicket reviveTicket;
        private StageRun reviveRun;
        private string reviveMessage;
        private UnityEngine.UI.Button continueButton;
        private TMP_Text continueLabel;
        private CharacterMotion heroMotion;
        private CombatFeedback feedback;
        private CombatAudio combatAudio;
        private UnityEngine.UI.Button retryButton;
        private UnityEngine.UI.Button homeButton;
        private readonly List<TowerView> towers = new List<TowerView>();
        private readonly List<Badge> badges = new List<Badge>();
        private readonly List<UnityEngine.UI.Image> progress = new List<UnityEngine.UI.Image>();
        private readonly Dictionary<string, InputActionReference> inputReferences = new Dictionary<string, InputActionReference>();
        private int stageIndex;
        private bool busy, preview;
        private bool paused, rewardGranted;
        private Rect lastSafeArea;
        private Vector2 lastScreen;
        public StageRun Run { get; private set; }
        public bool Busy => busy;
        public bool Paused => paused;
        public int StageIndex => stageIndex;
        public Camera GameCamera => gameCamera;
        public CombatFeedback Feedback => feedback;

        private sealed class TowerView
        {
            public Transform root;
            public Transform[] rooms;
            public Transform[] enemies;
            public CharacterMotion[] motions;
            public GameObject[] markers;
            public TowerSegmentPhysics[] segments;
            public TowerSegmentPhysics crown;
        }
        private sealed class Badge
        {
            public Transform target;
            public RectTransform rect;
            public Vector3 offset;
            public bool hidden;
            public GameUiShape face, rim, crown;
            public CanvasGroup opacity;
            public int tower = -1, room = -1;
        }

        public void Configure(CampaignConfig config, Camera camera)
        { campaign = config; gameCamera = camera; }

        private void Start()
        {
            preview = false;
            GamePreferences.Apply();
            if (campaign == null || campaign.stages == null || campaign.stages.Length == 0)
                throw new InvalidOperationException("Assign a campaign to TowerGameController.");
            RunSave saved = GameSave.Read<RunSave>(SaveKey, value => RunSave.SupportsVersion(value.version));
            HeroCenterCatalog catalog = HeroCenterCatalog.Load();
            HeroProfile profile = HeroProfile.Load(catalog);
            long startingPower = profile.CombatStartingPower(catalog);
            int highestStage = Mathf.Min(profile.HighestUnlockedStage, campaign.stages.Length - 1);
            if (PlayerPrefs.HasKey(CampaignConfig.SelectedStageKey))
            {
                stageIndex = Mathf.Clamp(PlayerPrefs.GetInt(CampaignConfig.SelectedStageKey), 0, highestStage);
                PlayerPrefs.DeleteKey(CampaignConfig.SelectedStageKey);
                saved = null;
            }
            else stageIndex = saved == null ? highestStage : Mathf.Clamp(saved.stageIndex, 0, campaign.stages.Length - 1);
            crownReward = 0;
            rewardGranted = false;
            if (saved == null || saved.stageIndex != stageIndex || saved.startingPower != startingPower ||
                !StageRun.TryRestore(campaign.stages[stageIndex], saved, out var restored))
                Run = new StageRun(campaign.stages[stageIndex], startingPower);
            else Run = restored;
            SaveProgress();
            RebuildPresentation();
        }

        public void BuildPreview()
        {
            preview = true;
            stageIndex = 0;
            Run = new StageRun(campaign.stages[0]);
            RebuildPresentation();
            UpdateLayout();
        }

        private void LateUpdate()
        {
            if (Run == null || gameCamera == null || canvasRect == null) return;
            UpdateLayout();
        }

        private void Update()
        {
            UpdateRewardedContinue();
            if (!preview && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (Run != null && (Run.Complete || Run.Failed)) ReturnToMenu();
                else SetPaused(!paused);
            }
        }

        private void UpdateLayout()
        {
            Vector2 dimensions = new Vector2(Screen.width, Screen.height);
            if (dimensions != lastScreen || Screen.safeArea != lastSafeArea)
            {
                lastScreen = dimensions;
                lastSafeArea = Screen.safeArea;
                GameUi.ConfigureScaler(safeArea.GetComponentInParent<UnityEngine.UI.CanvasScaler>());
                Canvas.ForceUpdateCanvases();
                GameUi.FitSafeArea(safeArea);
                GameUi.FitSafeArea((RectTransform)pauseCard.parent);
                resultCard.anchorMin = resultCard.anchorMax = (safeArea.anchorMin + safeArea.anchorMax) * 0.5f;
                gameCamera.orthographicSize = Mathf.Max(6.4f, 3.9f / gameCamera.aspect);
                Canvas.ForceUpdateCanvases();
            }
            foreach (Badge badge in badges)
            {
                if (badge.rect == null) continue;
                bool visible = (badge.tower < 0 || badge.tower == Run.TowerIndex) && !badge.hidden && badge.target != null && badge.target.gameObject.activeInHierarchy;
                badge.rect.gameObject.SetActive(visible);
                if (!visible) continue;
                // Let the swing pass across the floors above and below without
                // drawing their numbers across the weapon or the hero's face.
                if (badge.tower >= 0)
                {
                    float alpha = fightingRoom >= 0 && fightingRoom != badge.room ? 0.27f : 1;
                    badge.opacity.alpha = Mathf.MoveTowards(badge.opacity.alpha, alpha, Time.deltaTime * 7);
                }
                Vector3 position = badge.target.TransformPoint(badge.offset);
                if (badge.target == hero && busy)
                {
                    // Keep power in the open gap instead of over the next guard.
                    float away = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(HomeX, ActiveX - 1, hero.position.x));
                    position.x = Mathf.Lerp(position.x, -0.99f, away);
                    position.y -= away * 0.29f;
                }
                Vector3 screen = gameCamera.WorldToScreenPoint(position);
                RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 point);
                badge.rect.anchoredPosition = point;
            }
        }

        private void RebuildPresentation()
        {
            Transform previous = transform.Find("Presentation");
            if (previous != null)
            {
                previous.gameObject.SetActive(false);
                previous.name = "RetiredPresentation";
                if (Application.isPlaying) Destroy(previous.gameObject);
                else DestroyImmediate(previous.gameObject);
            }
            presentation = new GameObject("Presentation").transform;
            presentation.SetParent(transform, false);
            fightingRoom = -1;
            towers.Clear(); badges.Clear(); progress.Clear(); progressCrowns.Clear(); resultCrowns.Clear();
            surgeArmed = offerTraining = false;
            lastScreen = Vector2.zero;
            BuildWorld();
            BuildHud();
            SetBusy(false);
            RefreshHud();
            UpdateLayout();
            if (Run.Failed || Run.Complete) ShowResult();
        }

        private void BuildWorld()
        {
            var backdrop = new GameObject("PaintedBackdrop").AddComponent<GameBackdrop>();
            backdrop.transform.SetParent(presentation, false);
            backdrop.Configure(gameCamera, stageIndex / 6);
            if (!preview)
            {
                feedback = presentation.gameObject.AddComponent<CombatFeedback>();
                feedback.Configure(gameCamera, feedbackIntensity, stageIndex / 6);
                combatAudio = presentation.gameObject.AddComponent<CombatAudio>();
                combatAudio.Configure(feedbackVolume);
            }
            var home = new GameObject("HeroTower").transform;
            home.SetParent(presentation, false);
            home.position = new Vector3(HomeX, FloorY, 0);
            Model("HeroBalcony", home, Vector3.zero, 1);
            Model("TowerFoundation", home, Vector3.zero, 1);
            hero = Model("Knight", presentation, new Vector3(HomeX, FloorY + 0.12f, -0.12f), 0.86f);
            hero.localRotation = Quaternion.Euler(0, 180 - characterFacingAngle, 0);
            heroMotion = hero.GetComponent<CharacterMotion>();
            HeroCenterCatalog catalog = HeroCenterCatalog.Load();
            heroMotion.UseHeroLoadout(catalog, HeroProfile.Load(catalog));

            for (int t = 0; t < Run.Definition.towers.Length; t++)
            {
                var view = new TowerView();
                towers.Add(view);
                if (t < Run.TowerIndex) continue;
                int distance = t - Run.TowerIndex;
                view.root = new GameObject("EnemyTower_" + (t + 1)).transform;
                view.root.SetParent(presentation, false);
                view.root.position = new Vector3(ActiveX + distance * 2.9f, FloorY, distance * 2.4f);
                view.root.localScale = Vector3.one * Mathf.Pow(0.83f, distance);
                int count = Run.Definition.towers[t].enemies.Length;
                view.rooms = new Transform[count];
                view.enemies = new Transform[count];
                view.motions = new CharacterMotion[count];
                view.markers = new GameObject[count];
                view.segments = new TowerSegmentPhysics[count];
                int occupiedFloor = 0;
                for (int floor = 0; floor < count; floor++)
                {
                    int r = Run.RoomAtFloor(t, floor);
                    bool defeated = Run.IsDefeated(t, r);
                    float roomY = occupiedFloor * RoomHeight;
                    view.rooms[r] = Model("TowerRoom", view.root, new Vector3(0, roomY, 0), 1);
                    view.rooms[r].name = "Room_" + r;
                    view.rooms[r].gameObject.SetActive(!defeated);
                    var marker = Block("Target rim", view.root, new Vector3(0, roomY + 0.13f, -0.76f),
                        new Vector3(2.1f, 0.045f, 0.06f), "Eye_Amber");
                    marker.SetParent(view.rooms[r], true);
                    marker.gameObject.SetActive(false);
                    view.markers[r] = marker.gameObject;
                    if (defeated) continue;
                    // Rank is local to the original tower, so restoring a partial run preserves each guard.
                    var powers = Run.Definition.towers[t].enemies;
                    int weaker = 0;
                    foreach (var power in powers) if (power < powers[r]) weaker++;
                    int rank = count == 1 ? 2 : (2 * weaker + (count - 1) / 2) / (count - 1);
                    Transform enemy = Model("Goblin", view.root, new Vector3(0.12f, roomY + 0.12f, -0.12f), 0.805f, rank);
                    enemy.localRotation = Quaternion.Euler(0, 180 + characterFacingAngle * 0.72f, 0);
                    enemy.SetParent(view.rooms[r], true);
                    view.enemies[r] = enemy;
                    view.motions[r] = enemy.GetComponent<CharacterMotion>();
                    if (!preview)
                    {
                        view.segments[r] = view.rooms[r].gameObject.AddComponent<TowerSegmentPhysics>();
                        view.segments[r].Configure(RoomHeight, false, towerFallGravity, feedback, combatAudio);
                    }
                    occupiedFloor++;
                }
                Transform crown = Model("TowerCrown", view.root, new Vector3(0, occupiedFloor * RoomHeight, 0), 1);
                if (!preview)
                {
                    view.crown = crown.gameObject.AddComponent<TowerSegmentPhysics>();
                    view.crown.Configure(RoomHeight, true, towerFallGravity, feedback, combatAudio);
                    // A permanent support remains when the bottom occupied room is removed.
                    var support = view.root.gameObject.AddComponent<BoxCollider>();
                    support.center = new Vector3(0, -0.2f, 0);
                    support.size = new Vector3(2.46f, 0.2f, 1.46f);
                    support.contactOffset = 0.002f;
                }
                Model("TowerFoundation", view.root, Vector3.zero, 1);
                TintTower(view, distance == 0 ? 1 : 0.56f);
            }
        }

        private void BuildHud()
        {
            var canvasGo = new GameObject("GameCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            canvasGo.transform.SetParent(presentation, false);
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<UnityEngine.UI.CanvasScaler>();
            GameUi.ConfigureScaler(scaler);
            canvasRect = canvasGo.GetComponent<RectTransform>();
            var labels = Panel("PowerBadges", canvasRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            gainRect = UiShape("PowerGainPlate", labels, GameUiShape.Shape.Plate, Ink, 9).rectTransform;
            gainLabel = Text("PowerGain", gainRect, "", 43, GameUiTheme.CrownGold, GameTextRole.Number);
            gainLabel.alignment = TextAlignmentOptions.Center;
            gainLabel.textWrappingMode = TextWrappingModes.NoWrap;
            gainLabel.enableAutoSizing = true;
            gainLabel.fontSizeMin = 22;
            gainGroup = gainRect.gameObject.AddComponent<CanvasGroup>();
            gainRect.gameObject.SetActive(false);
            powerLabel = AddBadge(hero, new Vector3(0, 2.36f, 0), new Color(0.09f, 0.39f, 0.69f), labels, Run.Power);
            for (int t = Run.TowerIndex; t < towers.Count; t++)
            {
                TowerView view = towers[t];
                for (int r = 0; r < view.enemies.Length; r++)
                    if (view.enemies[r] != null)
                    {
                        AddBadge(view.enemies[r], new Vector3(0, 1.89f, 0), GuardRed, labels, Run.Definition.towers[t].enemies[r]);
                        Badge badge = badges[badges.Count - 1];
                        badge.tower = t;
                        badge.room = r;
                        var tab = UiShape("CrownTab", badge.rect, GameUiShape.Shape.Plate, Ink, 7).rectTransform;
                        Place(tab, new Vector2(0, 0.5f), Vector2.one * 0.5f, new Vector2(-26, 0), new Vector2(56, 64));
                        badge.crown = GameUiTheme.Crown(tab, Vector2.one * 0.5f, Vector2.zero, 44);
                        tab.gameObject.SetActive(false);
                    }
            }
            safeArea = Panel("SafeArea", canvasRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            var input = Panel("SwipeArea", safeArea, new Vector2(0, 0.15f), new Vector2(1, 0.83f),
                Vector2.zero, Vector2.zero, Color.clear);
            input.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            attackInput = input.gameObject.AddComponent<SwipeAttackInput>();
            attackInput.controller = this;
            var commands = battleOrders = Panel("BattleOrders", safeArea, new Vector2(0.025f, 0.018f), new Vector2(0.975f, 0.156f),
                Vector2.zero, Vector2.zero, Color.clear);
            UiShape("Leather", commands, GameUiShape.Shape.Plate, Ink, 24);
            Panel("BrassInlay", commands, new Vector2(0.035f, 0.96f), new Vector2(0.965f, 0.96f),
                Vector2.zero, Vector2.up * 2, Gold);
            GameUiTheme.Crown(commands, new Vector2(0.064f, 0.66f), Vector2.zero, 46);
            contractText = GameUi.Label("CrownOrder", commands, "", 36, GameUiTheme.CrownGold,
                new Vector2(0.103f, 0.495f), new Vector2(0.65f, 0.825f), GameTextRole.Action);
            aimHint = GameUi.Label("AimHint", commands, "", 32, Paper,
                new Vector2(0.042f, 0.12f), new Vector2(0.65f, 0.54f));
            surgeButton = GameUi.Button("Surge", commands, "Surge", ToggleSurge, true, 38);
            GameUi.Fit((RectTransform)surgeButton.transform, new Vector2(0.675f, 0.14f), new Vector2(0.976f, 0.84f));
            surgeLabel = surgeButton.GetComponentInChildren<TMP_Text>();
            foreach (TMP_Text label in new[] { aimHint, contractText, surgeLabel })
            {
                label.enableAutoSizing = true;
                label.fontSizeMin = 23;
                label.fontSizeMax = label.fontSize;
                if (label != surgeLabel) label.alignment = TextAlignmentOptions.MidlineLeft;
            }
            selectedRoom = -1;

            var header = Panel("Header", safeArea, new Vector2(0, 1), Vector2.one,
                new Vector2(22, -186), new Vector2(-22, -26), Color.clear);
            var ribbon = UiShape("KeepBanner", header, GameUiShape.Shape.Pennon, new Color32(36, 59, 65, 255), 25).rectTransform;
            ribbon.anchorMax = new Vector2(0.59f, 1);
            towerLabel = Text("StageNumber", ribbon, "", 29, GameUiTheme.ChapterColors[stageIndex / 6], GameTextRole.Action);
            Place(towerLabel.rectTransform, Vector2.up, Vector2.up, new Vector2(24, -8), new Vector2(520, 44));
            var title = Text("StageTitle", ribbon, CampaignConfig.KeepName(stageIndex), 54, Paper, GameTextRole.Display);
            GameUi.Fit(title.rectTransform, new Vector2(0, 0.19f), new Vector2(1, 0.69f));
            title.rectTransform.offsetMin = new Vector2(24, 0); title.rectTransform.offsetMax = new Vector2(-44, 0);
            title.enableAutoSizing = true; title.fontSizeMin = 30; title.fontSizeMax = 54;
            title.textWrappingMode = TextWrappingModes.NoWrap;
            retryButton = Button("Pause", header, "Pause", () => SetPaused(true), false);
            ((GameButton)retryButton).SetPauseIcon();
            GameUi.Fit((RectTransform)retryButton.transform, new Vector2(0.808f, 0.18f), Vector2.one);
            homeButton = Button("HeroCenterReturn", header, "Home", () =>
            {
                if (!busy) HeroCenterController.ReturnToHeroCenter();
            }, false);
            ((GameButton)homeButton).SetHeroIcon();
            GameUi.Fit((RectTransform)homeButton.transform, new Vector2(0.604f, 0.18f), new Vector2(0.796f, 1));
            int towerCount = Run.Definition.towers.Length;
            for (int t = 0; t < towerCount; t++)
            {
                var bar = Panel("TowerProgress_" + t, ribbon, new Vector2(0.04f + 0.84f * t / towerCount, 0),
                    new Vector2(0.04f + 0.84f * (t + 1) / towerCount, 0), new Vector2(0, 14),
                    new Vector2(-8, 21), new Color(0.17f, 0.29f, 0.32f));
                progress.Add(bar.GetComponent<UnityEngine.UI.Image>());
                progressCrowns.Add(GameUiTheme.Crown(bar, Vector2.one * 0.5f, Vector2.zero, 30));
            }

            resultPanel = Panel("ResultOverlay", canvasRect, Vector2.zero, Vector2.one,
                Vector2.zero, Vector2.zero, new Color(0.01f, 0.035f, 0.05f, 0.87f));
            resultPanel.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            var card = resultCard = Panel("ResultCard", resultPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-450, -280), new Vector2(450, 280), Ink);
            AddBorder(card);
            for (int i = 0; i < towerCount; i++)
                resultCrowns.Add(GameUiTheme.Crown(card, new Vector2(0.5f, 1),
                    new Vector2((i - (towerCount - 1) * 0.5f) * 99, -202), 76));
            resultTitle = Text("ResultTitle", card, "", 70, GameUiTheme.CrownGold, GameTextRole.Display);
            Place(resultTitle.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(820, 90));
            resultTitle.alignment = TextAlignmentOptions.Center;
            resultDetail = Text("ResultDetail", card, "", 34, Paper);
            Place(resultDetail.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 10), new Vector2(780, 135));
            resultDetail.alignment = TextAlignmentOptions.Center;
            continueButton = Button("Continue", card, "", Continue, true);
            continueLabel = continueButton.GetComponentInChildren<TMP_Text>();
            Place(continueButton.GetComponent<RectTransform>(), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 56), new Vector2(640, 112));
            reviveDetail = Text("ReviveBenefit", card, "Keep cleared rooms. Gain 20% current power.", 34, Paper);
            reviveDetail.alignment = TextAlignmentOptions.Center;
            Place(reviveDetail.rectTransform, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(0, 100), new Vector2(780, 84));
            reviveButton = GameUi.Button("WatchAdContinue", card, "Watch ad / +20% power", RequestRewardedContinue, true, 38);
            Place((RectTransform)reviveButton.transform, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(0, -18), new Vector2(740, 144));
            reviveStatus = Text("ReviveStatus", card, "", 29, GameUi.Muted);
            reviveStatus.alignment = TextAlignmentOptions.Center;
            Place(reviveStatus.rectTransform, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(0, -128), new Vector2(780, 62));
            retryNow = GameUi.Button("RetryNow", card, "Retry keep", RestartStage, true, 38);
            Place((RectTransform)retryNow.transform, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(0, -68), new Vector2(740, 144));
            retryNow.gameObject.SetActive(false);
            reviveDetail.gameObject.SetActive(false);
            reviveButton.gameObject.SetActive(false);
            reviveStatus.gameObject.SetActive(false);
            resultPanel.gameObject.SetActive(false);
            pausePanel = Panel("PauseOverlay", canvasRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.015f, 0.03f, 0.045f, 0.94f));
            pausePanel.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            var pauseSafe = GameUi.Rect("PauseSafe", pausePanel, Vector2.zero, Vector2.one);
            pauseCard = Panel("PauseCard", pauseSafe, new Vector2(0.06f, 0.15f), new Vector2(0.94f, 0.85f), Vector2.zero, Vector2.zero, Ink);
            AddBorder(pauseCard);
            pausePanel.gameObject.SetActive(false);

            if (!preview)
            {
                var eventsGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                eventsGo.transform.SetParent(presentation, false);
                var module = eventsGo.GetComponent<InputSystemUIInputModule>();
                var actions = InputSystem.actions;
                if (actions == null) throw new InvalidOperationException("Assign the project's InputSystem_Actions as project-wide actions.");
                module.actionsAsset = actions;
                module.point = UiAction(actions, "UI/Point");
                module.leftClick = UiAction(actions, "UI/Click");
                module.move = UiAction(actions, "UI/Navigate");
                module.submit = UiAction(actions, "UI/Submit");
                module.cancel = UiAction(actions, "UI/Cancel");
            }
        }

        private InputActionReference UiAction(InputActionAsset actions, string name)
        {
            if (inputReferences.TryGetValue(name, out InputActionReference reference)) return reference;
            reference = InputActionReference.Create(actions.FindAction(name, true));
            inputReferences.Add(name, reference);
            return reference;
        }

        private void OnDestroy()
        {
            CancelRewardedContinue();
            if (paused) Time.timeScale = 1;
            foreach (InputActionReference reference in inputReferences.Values)
                if (reference != null) { if (Application.isPlaying) Destroy(reference); else DestroyImmediate(reference); }
            inputReferences.Clear();
        }

        public void PreviewSwipe(Vector2 start, Vector2 end, bool allowTap = true)
        {
            if (CanAim) SelectRoom(GestureRoom(start, end, allowTap));
        }

        public void CancelAim()
        {
            if (CanAim) SelectRoom(-1);
        }

        public bool SubmitSwipe(Vector2 start, Vector2 end, bool allowTap = true)
        {
            if (!CanAim) return false;
            int room = GestureRoom(start, end, allowTap);
            SelectRoom(-1);
            if (room < 0) return false;
            SetBusy(true);
            bool surge = surgeArmed;
            surgeArmed = false;
            StartCoroutine(Attack(room, surge));
            return true;
        }

        public Vector2 EnemyScreenPosition(int room) => gameCamera.WorldToScreenPoint(
            towers[Run.TowerIndex].enemies[room].position + Vector3.up * 0.65f);

        private int GestureRoom(Vector2 start, Vector2 end, bool allowTap)
        {
            float threshold = TapSlop * 2;
            Vector2 delta = end - start;
            bool tap = allowTap && delta.sqrMagnitude < threshold * threshold * 0.25f;
            if (!tap && (delta.sqrMagnitude < threshold * threshold || delta.x < threshold * 0.5f)) return -1;
            // A badge sits near the ceiling of its room. Give it precedence over the next floor.
            TowerView tower = towers[Run.TowerIndex];
            foreach (Badge badge in badges)
            {
                if (badge.tower != Run.TowerIndex || badge.hidden || !badge.rect.gameObject.activeInHierarchy) continue;
                bool Hits(Vector2 point) => RectTransformUtility.RectangleContainsScreenPoint(badge.rect, point) ||
                    (badge.crown.gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint((RectTransform)badge.crown.transform.parent, point));
                if (Hits(end) && (!tap || Hits(start))) return badge.room;
            }
            float pixelsPerUnit = gameCamera.pixelHeight / (2 * gameCamera.orthographicSize);
            if (end.x > gameCamera.WorldToScreenPoint(tower.root.position).x + pixelsPerUnit * 1.55f) return -1;
            float best = pixelsPerUnit * RoomHeight * 0.54f;
            int nearest = -1;
            for (int i = 0; i < tower.enemies.Length; i++)
            {
                if (tower.enemies[i] == null || !tower.enemies[i].gameObject.activeInHierarchy) continue;
                Vector2 center = EnemyScreenPosition(i);
                if (tap && (Mathf.Abs(start.x - center.x) > pixelsPerUnit * 1.1f ||
                    Mathf.Abs(end.x - center.x) > pixelsPerUnit * 1.1f ||
                    Mathf.Abs(start.y - center.y) > pixelsPerUnit * RoomHeight * 0.54f)) continue;
                float distance = Mathf.Abs(end.y - center.y);
                if (distance < best) { best = distance; nearest = i; }
            }
            return nearest;
        }

        private void SelectRoom(int room)
        {
            if (room == selectedRoom) return;
            selectedRoom = room;
            TowerView tower = towers[Run.TowerIndex];
            for (int i = 0; i < tower.markers.Length; i++)
            {
                tower.markers[i].SetActive(i == room);
                if (tower.motions[i] != null) tower.motions[i].SetTargeted(i == room);
            }
            RefreshAimHint();
        }

        private void ToggleSurge()
        {
            if (!CanAim) return;
            attackInput.CancelGesture();
            if (offerTraining)
            {
                SetBusy(true);
                HeroCenterController.ReturnToTraining();
                return;
            }
            if (!Run.SurgeReady) return;
            surgeArmed = !surgeArmed;
            feedback.Arm(surgeArmed ? heroMotion.SwordTip : null);
            RefreshAimHint();
        }

        private void RefreshAimHint()
        {
            if (aimHint == null) return;
            if (Run.Complete || Run.Failed || busy)
            {
                surgeButton.interactable = false;
                return;
            }

            int tower = Run.TowerIndex;
            var goal = Run.Contract(stageIndex, tower);
            long[] enemies = Run.Definition.towers[tower].enemies;
            bool earned = Run.HasCrown(stageIndex, tower);
            bool active = Run.SurgeReady && goal.turn > Run.TowerKills && !Run.IsDefeated(tower, goal.room);
            bool due = active && goal.turn == Run.TowerKills + 1;
            bool unsafeOrder = due && !Run.CanFinishAfterSurge(goal.room);
            bool canBoost = false;
            for (int r = 0; r < enemies.Length; r++) canBoost |= Run.CanStrike(r, true);
            offerTraining = Run.PowerBlocked && !canBoost;
            surgeButton.interactable = CanAim && (Run.SurgeReady || offerTraining);
            string turn = goal.turn == 1 ? "first" : goal.turn == 2 ? "second" : "last";
            contractText.text = offerTraining ? "Outmatched" : unsafeOrder ? "Crown needs training" :
                earned ? "Crown won" : active ? "Surge " + GameUiTheme.Number(enemies[goal.room]) + " " + turn : "Crown missed";
            contractText.color = earned || active ? GameUiTheme.CrownGold : GameUi.Muted;
            bool primary = offerTraining || (!surgeArmed && Run.SurgeReady);
            if (surgeButton.IsPrimary != primary) surgeButton.SetPrimary(primary);
            surgeLabel.text = offerTraining ? "Train power" : !Run.SurgeReady ? "Surge used" :
                surgeArmed ? "Cancel" : "Surge\n+50%";
            foreach (Badge badge in badges)
            {
                if (badge.tower != tower) continue;
                bool selected = selectedRoom == badge.room;
                bool wins = Run.CanStrike(badge.room, surgeArmed);
                badge.crown.transform.parent.gameObject.SetActive(active && goal.room == badge.room);
                badge.crown.color = unsafeOrder ? GameUi.Muted : GameUiTheme.CrownGold;
                badge.rim.color = selected ? Color.white : active && goal.room == badge.room ? GameUiTheme.CrownGold : Gold;
                badge.face.color = wins && (surgeArmed || selected) ? new Color32(19, 104, 87, 255) : GuardRed;
                badge.rect.localScale = Vector3.one * (selected && !GamePreferences.ReducedMotion ? 1.12f : 1);
            }
            aimHint.color = Paper;
            if (selectedRoom >= 0)
            {
                long enemy = enemies[selectedRoom];
                bool wins = Run.CanStrike(selectedRoom, surgeArmed);
                aimHint.color = wins ? VictoryGreen : new Color32(255, 177, 154, 255);
                if (!wins)
                    aimHint.text = Run.CanStrike(selectedRoom, true) ? "Defeat. Slide left, then use Surge." :
                        "Defeat. You need " + GameUiTheme.Number(enemy + 1) + " power.";
                else if (surgeArmed && !Run.CanFinishAfterSurge(selectedRoom))
                    aimHint.text = "Victory, but you will be stuck. Save Surge.";
                else
                    aimHint.text = (surgeArmed && due && goal.room == selectedRoom ? "Victory + crown" : "Victory") +
                        "   /   " + GameUiTheme.Number(Run.Power) + " + " + GameUiTheme.Number(enemy) + " = " + GameUiTheme.Number(Run.Power + enemy);
                return;
            }
            if (offerTraining) aimHint.text = "Train for a fresh attempt or pause to restart.";
            else if (surgeArmed) aimHint.text = "Strike below " + GameUiTheme.Number(Run.AttackPower(true)) + ". Gain only the guard's power.";
            else if (Run.PowerBlocked) aimHint.text = "Use Surge to break through.";
            else if (unsafeOrder) aimHint.text = "Save Surge for the last guard.";
            else if (due) aimHint.text = "Tap Surge, then the crowned guard.";
            else aimHint.text = "Hold to preview. Slide left to cancel.";
        }

        private IEnumerator Attack(int room, bool surge)
        {
            int index = Run.TowerIndex;
            TowerView tower = towers[index];
            Transform enemy = tower.enemies[room];
            CharacterMotion enemyMotion = tower.motions[room];
            long gained = Run.Definition.towers[index].enemies[room];
            long previousPower = Run.Power;
            Vector3 home = hero.position;
            Vector3 destination = enemy.position + new Vector3(-0.82f, 0.035f, -1.03f);
            surgeLabel.text = surge ? "Surging" : "Striking";
            fightingRoom = room;
            enemyMotion.SetTargeted(true);
            yield return PoseHero(CombatPose.Anticipate, surge ? 0.12f : 0.085f);
            feedback.Landing(home, surge ? 0.72f : 0.45f);
            yield return MoveHero(home, destination, attackDuration, 0.81f);
            enemyMotion.Pose(CombatPose.Guard, 1);
            feedback.Landing(destination);
            yield return PoseHero(CombatPose.Windup, surge ? 0.14f : 0.105f);
            combatAudio.Play(surge ? CombatSound.Surge : CombatSound.Swing);
            feedback.Slash(enemy.position, surge);
            heroMotion.BeginSwing(surge);
            yield return PoseHero(CombatPose.Strike, surge ? 0.128f : 0.112f);
            AttackOutcome outcome = Run.Attack(index, room, surge);
            SaveProgress(); // Save the resolved transaction, before cosmetic animations can be interrupted.
            // Resolve once at the sampled contact frame. Keep the effect on the
            // near face of the guard even for equipment of different proportions.
            Vector3 contact = heroMotion.SwordTip.position;
            contact.x = Mathf.Clamp(contact.x, enemy.position.x - 0.32f, enemy.position.x);
            contact.y = Mathf.Clamp(contact.y, enemy.position.y + 0.48f, enemy.position.y + 0.88f);
            contact.z = enemy.position.z;
            feedback.Impact(contact, outcome != AttackOutcome.Lost, surge);
            if (outcome != AttackOutcome.Lost)
            {
                aimHint.text = "+" + GameUiTheme.Number(gained) + " power";
                aimHint.color = VictoryGreen;
                if (surge && Run.HasCrown(stageIndex, index))
                {
                    contractText.text = "Crown won";
                    progressCrowns[index].gameObject.SetActive(true);
                }
            }
            GamePreferences.Impact();
            if (outcome == AttackOutcome.Lost)
            {
                combatAudio.Play(CombatSound.Failure);
                if (!GamePreferences.ReducedMotion) heroMotion.HitFlash(0.42f);
                yield return new WaitForSeconds(0.055f);
                for (float time = 0; time < 0.19f; time += Time.deltaTime)
                {
                    float t = time / 0.19f;
                    heroMotion.Pose(CombatPose.Recoil, t);
                    heroMotion.HitFlash(GamePreferences.ReducedMotion ? 0 : 0.42f * (1 - t));
                    enemyMotion.Pose(CombatPose.Guard, 1 - Mathf.SmoothStep(0, 1, t));
                    yield return null;
                }
                fightingRoom = -1;
                enemyMotion.Release();
                yield return MoveHero(destination, home, attackDuration, 0.43f);
                heroMotion.Release();
                heroMotion.ReactToLanding(1);
                feedback.Landing(home, 0.84f);
                SetBusy(false);
                ShowResult();
                yield break;
            }
            combatAudio.Play(CombatSound.Hit);
            foreach (Badge badge in badges) if (badge.target == enemy) badge.hidden = true;
            enemyMotion.HitFlash(GamePreferences.ReducedMotion ? 0.1f : 0.39f);
            // Only the actors hold at contact. Scaled time lets Pause freeze this beat.
            yield return new WaitForSeconds(surge ? 0.075f : 0.043f);
            StartCoroutine(CountPower(previousPower, Run.Power));
            StartCoroutine(FloatingPower(gained, new Vector3(-1.05f, enemy.position.y + 0.38f, 0)));
            feedback.PowerTransfer(enemy.position, hero);
            Transform floor = tower.rooms[room];
            // Detach only the defeated guard. Survivors still ride their physics bodies.
            enemy.SetParent(tower.root, true);
            float recovery = surge ? 0.235f : 0.205f;
            bool cracked = false;
            for (float time = 0; time < recovery; time += Time.deltaTime)
            {
                float t = time / recovery;
                enemyMotion.Pose(CombatPose.Defeat, t);
                enemyMotion.HitFlash((GamePreferences.ReducedMotion ? 0.1f : 0.39f) * Mathf.Clamp01(1 - 4 * t));
                heroMotion.Pose(CombatPose.Recover, t);
                if (!cracked && t >= 0.44f)
                {
                    cracked = true;
                    feedback.Fracture(floor.position);
                }
                if (!GamePreferences.ReducedMotion)
                {
                    float crumble = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0.44f, 1, t));
                    floor.localScale = new Vector3(1 - crumble * 0.08f, 1 - crumble * 0.92f, 1);
                }
                yield return null;
            }
            heroMotion.Pose(CombatPose.Recover, 1);
            fightingRoom = -1;
            enemy.gameObject.SetActive(false);
            tower.rooms[room].gameObject.SetActive(false);
            Coroutine settling = StartCoroutine(SettleTower(index));
            yield return MoveHero(destination, home, attackDuration, 0.45f);
            feedback.Landing(home);
            combatAudio.Play(CombatSound.Power);
            heroMotion.Release();
            heroMotion.ReactToLanding(1);
            // Keep input locked until the crown and every surviving room have landed.
            yield return settling;
            if (outcome == AttackOutcome.TowerCleared || outcome == AttackOutcome.StageCleared)
            {
                yield return CollapseAndAdvance(index);
            }
            RefreshHud();
            SetBusy(false);
            if (Run.Complete) ShowResult();
        }

        private IEnumerator SettleTower(int index)
        {
            TowerView tower = towers[index];
            int occupiedFloors = 0;
            for (int floor = 0; floor < tower.rooms.Length; floor++)
            {
                int r = Run.RoomAtFloor(index, floor);
                if (Run.IsDefeated(index, r)) continue;
                tower.segments[r].DropTo(occupiedFloors++ * RoomHeight);
            }
            tower.crown.DropTo(occupiedFloors * RoomHeight);
            bool falling;
            do
            {
                yield return null;
                falling = tower.crown.IsSettling;
                foreach (TowerSegmentPhysics segment in tower.segments)
                    if (segment != null && segment.gameObject.activeInHierarchy) falling |= segment.IsSettling;
            } while (falling);
        }

        private IEnumerator MoveHero(Vector3 a, Vector3 b, float duration, float arc)
        {
            bool returning = b.x < a.x;
            if (GamePreferences.ReducedMotion) arc = 0;
            // Keep the takeoff quick while giving high floors a little more air time.
            duration += Mathf.Min(0.085f, Mathf.Abs(b.y - a.y) * 0.022f);
            for (float time = 0; time < duration; time += Time.deltaTime)
            {
                float t = Mathf.Clamp01(time / duration);
                float travel = Mathf.Lerp(t, Mathf.SmoothStep(0, 1, t), 0.55f);
                hero.position = Vector3.Lerp(a, b, travel) + Vector3.up * (4 * t * (1 - t) * arc);
                float tilt = (returning ? -1 : 1) * Mathf.Sin(t * Mathf.PI);
                if (!GamePreferences.ReducedMotion)
                    hero.localRotation = Quaternion.Euler(0, 180 - characterFacingAngle - 17 * tilt, 0);
                heroMotion.Pose(CombatPose.Flight, t);
                yield return null;
            }
            hero.position = b;
            hero.localRotation = Quaternion.Euler(0, 180 - characterFacingAngle, 0);
            heroMotion.Pose(CombatPose.Flight, 1);
        }

        private IEnumerator PoseHero(CombatPose pose, float duration)
        {
            for (float time = 0; time < duration; time += Time.deltaTime)
            {
                float t = time / duration;
                if (pose == CombatPose.Strike)
                {
                    t = t * (0.52f + 0.48f * t);
                    feedback.Sweep(t);
                }
                heroMotion.Pose(pose, t);
                yield return null;
            }
            heroMotion.Pose(pose, 1);
            if (pose == CombatPose.Strike) feedback.Sweep(1);
            if (pose == CombatPose.Celebrate) heroMotion.Release();
        }

        private IEnumerator CountPower(long from, long to)
        {
            SizeHeroBadge(to);
            RectTransform badge = powerLabel.transform.parent as RectTransform;
            for (float time = 0; time < 0.38f; time += Time.deltaTime)
            {
                float t = Mathf.Clamp01(time / 0.38f);
                powerLabel.text = GameUiTheme.Number(from + (long)((to - from) * (double)Mathf.SmoothStep(0, 1, t)));
                badge.localScale = Vector3.one * (GamePreferences.ReducedMotion ? 1 : 1 + Mathf.Sin(t * Mathf.PI) * 0.18f);
                yield return null;
            }
            powerLabel.text = GameUiTheme.Number(to);
            badge.localScale = Vector3.one;
        }

        private IEnumerator FloatingPower(long amount, Vector3 position)
        {
            gainRect.gameObject.SetActive(true);
            gainLabel.text = "+" + GameUiTheme.Number(amount);
            float width = Mathf.Clamp(gainLabel.GetPreferredValues().x + 36, 104, 265);
            Place(gainRect, Vector2.one * 0.5f, Vector2.one * 0.5f, Vector2.zero, new Vector2(width, 58));
            Vector3 screen = gameCamera.WorldToScreenPoint(position);
            RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, screen, null, out Vector2 start);
            for (float time = 0; time < 0.48f; time += Time.deltaTime)
            {
                float t = time / 0.48f;
                gainRect.anchoredPosition = start + Vector2.up * (GamePreferences.ReducedMotion ? 0 : Mathf.SmoothStep(0, 64, t));
                gainRect.localScale = Vector3.one * (GamePreferences.ReducedMotion ? 1 : 1 + 0.12f * Mathf.Sin(Mathf.PI * Mathf.Clamp01(t * 3)));
                gainGroup.alpha = Mathf.Clamp01((1 - t) * 4);
                yield return null;
            }
            gainRect.gameObject.SetActive(false);
        }

        private IEnumerator CollapseAndAdvance(int index)
        {
            Transform collapsing = towers[index].root;
            // The cleared structure is now an outgoing visual; remove its collision support.
            foreach (Collider collider in collapsing.GetComponentsInChildren<Collider>()) collider.enabled = false;
            feedback.Collapse(collapsing.position);
            combatAudio.Play(CombatSound.Collapse);
            Vector3 start = collapsing.position;
            float fall = GamePreferences.ReducedMotion ? 0 : 0.36f;
            for (float time = 0; time < fall; time += Time.deltaTime)
            {
                float t = time / fall;
                collapsing.position = start + new Vector3(0, -7 * t * t, 0);
                collapsing.rotation = Quaternion.Euler(0, 0, t * -17);
                collapsing.localScale = Vector3.one * (1 - t * 0.55f);
                yield return null;
            }
            collapsing.gameObject.SetActive(false);
            Destroy(collapsing.gameObject);
            if (Run.Complete) yield break;
            var starts = new List<Vector3>();
            var scales = new List<Vector3>();
            for (int i = Run.TowerIndex; i < towers.Count; i++)
            { starts.Add(towers[i].root.position); scales.Add(towers[i].root.localScale); }
            float advance = GamePreferences.ReducedMotion ? 0 : 0.38f;
            for (float time = 0; time < advance; time += Time.deltaTime)
            {
                float t = Mathf.SmoothStep(0, 1, time / advance);
                for (int i = Run.TowerIndex; i < towers.Count; i++)
                {
                    int offset = i - Run.TowerIndex;
                    Transform moving = towers[i].root;
                    moving.position = Vector3.Lerp(starts[offset], new Vector3(ActiveX + offset * 2.9f, FloorY, offset * 2.4f), t);
                    moving.localScale = Vector3.Lerp(scales[offset], Vector3.one * Mathf.Pow(0.83f, offset), t);
                }
                yield return null;
            }
            for (int i = Run.TowerIndex; i < towers.Count; i++)
            {
                int offset = i - Run.TowerIndex;
                towers[i].root.position = new Vector3(ActiveX + offset * 2.9f, FloorY, offset * 2.4f);
                towers[i].root.localScale = Vector3.one * Mathf.Pow(0.83f, offset);
            }
            TintTower(towers[Run.TowerIndex], 1);
            feedback.Landing(towers[Run.TowerIndex].root.position);
        }

        public void RestartStage()
        {
            if (busy) return;
            CancelRewardedContinue();
            SetPaused(false);
            StopAllCoroutines();
            crownReward = 0;
            rewardGranted = false;
            HeroCenterCatalog catalog = HeroCenterCatalog.Load();
            Run = new StageRun(campaign.stages[stageIndex], HeroProfile.Load(catalog).CombatStartingPower(catalog));
            RebuildPresentation();
            SaveProgress();
        }

        public void Continue()
        {
            if (busy || (!Run.Complete && !Run.Failed)) return;
            if (Run.Failed) { ReturnToMenu(); return; }
            stageIndex = (stageIndex + 1) % campaign.stages.Length;
            RestartStage();
        }

        private void ReturnToMenu()
        {
            CancelRewardedContinue();
            if (Run != null && Run.Failed)
            {
                PlayerPrefs.SetInt(CampaignConfig.SelectedStageKey, stageIndex);
                PlayerPrefs.Save();
            }
            HeroCenterController.ReturnToHeroCenter();
        }

        private void RefreshHud()
        {
            powerLabel.text = GameUiTheme.Number(Run.Power);
            SizeHeroBadge(Run.Power);
            towerLabel.text = "KEEP " + (stageIndex + 1).ToString("00") + "     /     TOWER " +
                Mathf.Min(progress.Count, Run.TowerIndex + 1) + " OF " + progress.Count;
            for (int i = 0; i < progress.Count; i++)
            {
                progressCrowns[i].gameObject.SetActive(Run.HasCrown(stageIndex, i));
                progress[i].color = i < Run.TowerIndex ? Gold : i == Run.TowerIndex ? new Color(0.24f, 0.69f, 0.64f) : new Color(0.17f, 0.29f, 0.32f);
            }
        }

        private void ShowResult()
        {
            bool complete = Run.Complete;
            battleOrders.gameObject.SetActive(false);
            resultCard.sizeDelta = new Vector2(900, complete ? 658 : 820);
            for (int i = 0; i < resultCrowns.Count; i++)
            {
                resultCrowns[i].gameObject.SetActive(complete);
                resultCrowns[i].color = Run.HasCrown(stageIndex, i) ? GameUiTheme.CrownGold : new Color32(60, 84, 88, 255);
            }
            Place(resultDetail.rectTransform, Vector2.one * 0.5f, Vector2.one * 0.5f,
                new Vector2(0, complete ? -8 : 200), new Vector2(780, complete ? 135 : 100));
            Place((RectTransform)continueButton.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, 56), new Vector2(640, complete ? 132 : 122));
            reviveDetail.gameObject.SetActive(!complete);
            reviveButton.gameObject.SetActive(!complete);
            reviveStatus.gameObject.SetActive(!complete);
            resultPanel.gameObject.SetActive(true);
            resultTitle.text = !complete ? "Hero defeated" : stageIndex == campaign.stages.Length - 1 ? "Journey complete" :
                stageIndex % 6 == 5 ? "Chapter complete" : "Keep captured";
            resultDetail.enableAutoSizing = true;
            resultDetail.fontSizeMin = 25; resultDetail.fontSizeMax = 34;
            var profile = HeroProfile.Load(HeroCenterCatalog.Load());
            resultDetail.text = complete
                ? Run.CrownCount(stageIndex) + " / " + towers.Count + " crowns     " + GameUiTheme.Number(Run.Power) + " final power\n" +
                    (rewardGranted ? "+" + profile.GoldWithBonus(CampaignConfig.GoldReward(stageIndex)) + " gold    +" +
                        (CampaignConfig.GemReward(stageIndex) + crownReward) + " gems" :
                        crownReward > 0 ? "New best    +" + crownReward + " gems" : "Best score    " + profile.bestCrowns[stageIndex] + " / 5 crowns")
                : GameUiTheme.Number(Run.Power) + " power    /    " + Run.DefeatedCount + " of " + Run.RoomCount + " guards defeated";
            continueLabel.text = complete ? (stageIndex == campaign.stages.Length - 1 ? "Play again" : "Next keep") : "Main menu";
            ((GameButton)continueButton).SetPrimary(complete);
            ((GameButton)continueButton).SetRestartIcon(complete && stageIndex == campaign.stages.Length - 1);
            reviveMessage = null;
            RefreshRewardedContinue();
            if (!preview)
            {
                StartCoroutine(RevealResult());
                if (complete)
                {
                    feedback.Victory(hero.position);
                    combatAudio.Play(CombatSound.Power);
                    StartCoroutine(PoseHero(CombatPose.Celebrate, 0.55f));
                }
            }
        }

        public void RequestRewardedContinue()
        {
            if (preview || busy || Run == null || !Run.Failed || reviveTicket != null) return;
            if (RewardedContinueAds.TryShow(out var ticket))
            {
                reviveTicket = ticket;
                reviveRun = Run;
                reviveMessage = null;
            }
            else reviveMessage = "No ad available right now. You can return to the main menu.";
            RefreshRewardedContinue();
        }

        private void UpdateRewardedContinue()
        {
            if (reviveTicket != null && reviveTicket.Result != RewardedContinueResult.Pending)
            {
                RewardedContinueResult result = reviveTicket.Result;
                StageRun expectedRun = reviveRun;
                reviveTicket = null; reviveRun = null;
                if (Run == expectedRun && Run.Failed)
                {
                    if (result == RewardedContinueResult.Rewarded && Run.TryReviveWithPowerBoost())
                    {
                        StopAllCoroutines();
                        SetPaused(false);
                        SaveProgress();
                        RebuildPresentation();
                    }
                    else reviveMessage = result == RewardedContinueResult.Skipped
                        ? "Ad not finished. No power boost was granted."
                        : "Ad unavailable. Return to the main menu or try again.";
                }
            }
            if (Run != null && Run.Failed && resultPanel != null && resultPanel.gameObject.activeSelf)
                RefreshRewardedContinue();
        }

        private void RefreshRewardedContinue()
        {
            if (reviveButton == null || Run == null || !Run.Failed) return;
            bool waiting = reviveTicket != null;
            bool available = !preview && !waiting && RewardedContinueAds.IsReady;
            reviveButton.interactable = available;
            bool showAd = available || waiting;
            reviveButton.gameObject.SetActive(showAd);
            retryNow.gameObject.SetActive(!showAd);
            reviveDetail.text = showAd ? "Keep your rooms and gain 20% power." :
                Run.PowerBlocked && !Run.SurgeReady ? "Gold saved. Try saving Surge for the last guard." :
                "Gold saved. Hold a guard to preview the fight.";
            reviveStatus.gameObject.SetActive(showAd);

            reviveStatus.text = waiting ? "Waiting for the ad to finish..." : reviveMessage ??
                (available ? "Finish the ad to gain 20% power and continue." : "No ad available right now. You can return to the main menu.");
        }

        private void CancelRewardedContinue()
        {
            reviveTicket?.Cancel();
            reviveTicket = null; reviveRun = null; reviveMessage = null;
        }

        private IEnumerator RevealResult()
        {
            Transform card = resultPanel.Find("ResultCard");
            for (float time = 0; time < 0.23f; time += Time.unscaledDeltaTime)
            {
                float t = 1 - Mathf.Pow(1 - Mathf.Clamp01(time / 0.23f), 3);
                card.localScale = GamePreferences.ReducedMotion ? Vector3.one : Vector3.one * Mathf.Lerp(0.9f, 1, t);
                yield return null;
            }
            card.localScale = Vector3.one;
        }

        private void SetBusy(bool value)
        {
            busy = value;
            RefreshAimHint();
            if (retryButton != null) retryButton.interactable = true;
            if (homeButton != null) homeButton.interactable = !value;
        }

        private void SaveProgress()
        {
            if (preview || Run == null) return;
            HeroProfile profile = HeroProfile.Load(HeroCenterCatalog.Load());
            bool profileChanged = profile.ClaimCombatReward(Run.RunId, stageIndex, Run.DefeatedCount);
            if (Run.Complete)
            {
                if (profile.ClaimStageReward(stageIndex)) { profileChanged = true; rewardGranted = true; }
                int bonus = profile.ClaimCrowns(stageIndex, Run.CrownCount(stageIndex));
                if (bonus > 0) { profileChanged = true; crownReward = bonus; }
            }
            if (profileChanged) profile.Save();
            GameSave.Write(SaveKey, Run.Save(stageIndex));
        }
        private void OnApplicationPause(bool background)
        {
            if (!background || preview || Run == null) return;
            SaveProgress();
            if (!Run.Complete && !Run.Failed) SetPaused(true);
        }
        private void OnApplicationQuit() => SaveProgress();

        public void SetPaused(bool value)
        {
            if (pausePanel == null) return;
            if (value) attackInput?.CancelGesture();
            paused = value; RefreshAimHint(); Time.timeScale = value ? 0 : 1;
            pausePanel.gameObject.SetActive(value);
            if (value) BuildPauseMenu();
        }

        private void ClearPauseCard()
        {
            for (int i = pauseCard.childCount - 1; i >= 0; i--)
            { GameObject child = pauseCard.GetChild(i).gameObject; child.SetActive(false); Destroy(child); }
        }

        private void BuildPauseMenu()
        {
            ClearPauseCard();
            GameUi.Label("PauseTitle", pauseCard, "Take a breath", 64, Paper, new Vector2(0.06f, 0.81f), new Vector2(0.94f, 0.96f), GameTextRole.Display);
            GameUi.Label("PauseStage", pauseCard, CampaignConfig.Chapter(stageIndex) + " / Keep " + (stageIndex + 1), 32, GameUi.Muted,
                new Vector2(0.06f, 0.73f), new Vector2(0.94f, 0.82f));
            PauseAction("Resume", "Resume", () => SetPaused(false), 0.58f, true);
            PauseAction("RestartFromPause", "Restart keep", () => { busy = false; RestartStage(); }, 0.44f);
            PauseAction("GameplaySettings", "Settings", BuildGameplaySettings, 0.30f);
            PauseAction("PauseHome", "Hero Center", () => { SaveProgress(); SetPaused(false); HeroCenterController.ReturnToHeroCenter(); }, 0.16f);
        }

        private void PauseAction(string name, string caption, UnityEngine.Events.UnityAction action, float bottom, bool primary = false)
        {
            var button = GameUi.Button(name, pauseCard, caption, action, primary, 36);
            GameUi.Fit((RectTransform)button.transform, new Vector2(0.12f, bottom), new Vector2(0.88f, bottom + 0.11f));
        }

        private void BuildGameplaySettings()
        {
            ClearPauseCard();
            GameUi.Settings(pauseCard, BuildPauseMenu, () => GameplayInformation("How to play", GameUi.HelpText),
                () => GameplayInformation("About & privacy", GameUi.AboutText));
        }

        private void GameplayInformation(string title, string copy)
        {
            ClearPauseCard();
            GameUi.Label("InformationTitle", pauseCard, title, 60, Paper, new Vector2(0.06f, 0.85f), new Vector2(0.94f, 0.97f), GameTextRole.Display);
            var info = GameUi.Label("InformationText", pauseCard, copy, 34, GameUi.Muted, new Vector2(0.09f, 0.23f), new Vector2(0.91f, 0.84f));
            info.enableAutoSizing = true; info.fontSizeMin = 22; info.fontSizeMax = 34;
            PauseAction("InformationBack", "Back", BuildGameplaySettings, 0.06f, true);
        }

        private TMP_Text AddBadge(Transform target, Vector3 offset, Color color, Transform parent, long power)
        {
            float width = GameUiTheme.PowerBadgeWidth(power);
            var badge = Panel("Power_" + power, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(-width * 0.5f, -32), new Vector2(width * 0.5f, 32), Color.clear);
            var rim = UiShape("Rim", badge, GameUiShape.Shape.Plate, new Color(0.77f, 0.7f, 0.5f), 5);
            GameUiShape face = UiShape("Face", badge, GameUiShape.Shape.Plate, color, 4);
            face.rectTransform.offsetMin = Vector2.one * 2;
            face.rectTransform.offsetMax = -Vector2.one * 2;
            TMP_Text label = Text("Number", badge, GameUiTheme.Number(power), 44, Color.white, GameTextRole.Number);
            label.alignment = TextAlignmentOptions.Center;
            label.enableAutoSizing = true;
            label.margin = new Vector4(10, 0, 10, 0);
            label.fontSizeMin = 20;
            label.fontSizeMax = 44;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            badges.Add(new Badge { target = target, opacity = badge.gameObject.AddComponent<CanvasGroup>(), rect = badge, offset = offset, face = face, rim = rim });
            return label;
        }

        private void SizeHeroBadge(long power)
        {
            if (powerLabel != null)
                ((RectTransform)powerLabel.transform.parent).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, GameUiTheme.PowerBadgeWidth(power));
        }

        private void TintTower(TowerView tower, float brightness)
        {
            foreach (Renderer renderer in tower.root.GetComponentsInChildren<Renderer>())
            {
                var block = new MaterialPropertyBlock();
                Material material = renderer.sharedMaterial;
                Color color = material.GetColor(BaseColor);
                block.SetColor(BaseColor, new Color(color.r * brightness, color.g * brightness, color.b * brightness, color.a));
                renderer.SetPropertyBlock(block);
            }
        }

        private static Material Mat(string name) => Resources.Load<Material>("Materials/" + name);

        private Transform Model(string name, Transform parent, Vector3 position, float scale, int rank = 0)
        {
            Transform obj;
            if (name == "Knight")
            {
                obj = new GameObject(name).transform;
                obj.SetParent(parent, false);
            }
            else
            {
                string path = "Regalia/" + name + (name == "Goblin" ? rank : stageIndex / 6);
                var source = Resources.Load<GameObject>(path);
                if (source == null) throw new InvalidOperationException("Missing model " + path);
                obj = Instantiate(source, parent).transform;
            }
            obj.name = name;
            obj.localPosition = position;
            obj.localScale = Vector3.one * scale;
            obj.localRotation = Quaternion.Euler(0, 180, 0);
            if (name == "Knight" || name == "Goblin") obj.gameObject.AddComponent<CharacterMotion>().Configure(name == "Knight");
            return obj;
        }

        private static Transform Block(string name, Transform parent, Vector3 position, Vector3 size, string material)
        {
            GameObject obj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name = name;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = position;
            obj.transform.localScale = size;
            obj.GetComponent<Renderer>().sharedMaterial = Mat(material);
            Collider collider = obj.GetComponent<Collider>();
            if (Application.isPlaying) Destroy(collider); else DestroyImmediate(collider);
            return obj.transform;
        }

        private static RectTransform Panel(string name, Transform parent, Vector2 min, Vector2 max, Vector2 lower, Vector2 upper, Color color)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            obj.transform.SetParent(parent, false);
            var rect = obj.GetComponent<RectTransform>();
            rect.anchorMin = min; rect.anchorMax = max; rect.offsetMin = lower; rect.offsetMax = upper;
            var image = obj.GetComponent<UnityEngine.UI.Image>();
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        private static TMP_Text Text(string name, Transform parent, string value, float size, Color color,
            GameTextRole role = GameTextRole.Body)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            obj.transform.SetParent(parent, false);
            TMP_Text text = obj.GetComponent<TextMeshProUGUI>();
            text.font = GameUiTheme.Font(role);
            text.fontStyle = FontStyles.Normal;
            text.text = value; text.fontSize = size; text.color = color;
            text.raycastTarget = false;
            text.textWrappingMode = TextWrappingModes.Normal;
            var rect = text.rectTransform;
            rect.anchorMin = Vector2.zero; rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero; rect.offsetMax = Vector2.zero;
            return text;
        }

        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        { rect.anchorMin = rect.anchorMax = anchor; rect.pivot = pivot; rect.sizeDelta = size; rect.anchoredPosition = position; }

        private static UnityEngine.UI.Button Button(string name, Transform parent, string label,
            UnityEngine.Events.UnityAction callback, bool primary)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            GameUiShape rim = rect.gameObject.AddComponent<GameUiShape>();
            rim.Configure(GameUiShape.Shape.Plate, Color.white);
            rim.raycastTarget = true;
            GameUiShape face = UiShape("Face", rect, GameUiShape.Shape.Plate, Color.white, 6);
            face.rectTransform.offsetMin = Vector2.one * 2;
            face.rectTransform.offsetMax = -Vector2.one * 2;
            var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
            content.SetParent(rect, false);
            Stretch(content);
            GameUiShape icon = UiShape("ActionIcon", content, primary ? GameUiShape.Shape.Forward : GameUiShape.Shape.Restart, Color.white);
            TMP_Text text = Text("Label", content, label, 36, Color.white, GameTextRole.Action);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            // Centre the icon and label as a single group, independent of the button width.
            float labelWidth = primary ? 240 : 100;
            Place(text.rectTransform, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(24, 1), new Vector2(labelWidth, 66));
            Place(icon.rectTransform, Vector2.one * 0.5f, Vector2.one * 0.5f,
                new Vector2(-labelWidth * 0.5f - 8, 0), new Vector2(40, 40));
            var button = rect.gameObject.AddComponent<GameButton>();
            button.onClick.AddListener(GameAudio.Click);
            button.onClick.AddListener(callback);
            button.Configure(primary, rim, face, icon, text, content);
            return button;
        }

        private static GameUiShape UiShape(string name, Transform parent, GameUiShape.Shape shape, Color color, float corner = 8)
        {
            var obj = new GameObject(name, typeof(RectTransform), typeof(GameUiShape));
            obj.transform.SetParent(parent, false);
            var graphic = obj.GetComponent<GameUiShape>();
            graphic.Configure(shape, color, corner);
            graphic.raycastTarget = false;
            Stretch(graphic.rectTransform);
            return graphic;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one * 0.5f;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static void AddBorder(RectTransform rect)
        {
            Color border = new Color(Gold.r, Gold.g, Gold.b, 0.38f);
            Panel("BorderTop", rect, new Vector2(0, 1), Vector2.one, new Vector2(0, -1.5f), Vector2.zero, border);
            Panel("BorderBottom", rect, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 1.5f), border);
            Panel("BorderLeft", rect, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(1.5f, 0), border);
            Panel("BorderRight", rect, new Vector2(1, 0), Vector2.one, new Vector2(-1.5f, 0), Vector2.zero, border);
        }
    }
}
