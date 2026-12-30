using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;

namespace TowerTrials
{
    public sealed class HeroCenterController : MonoBehaviour
    {
        [SerializeField] private HeroCenterCatalog catalog;
        private static readonly Color Ink = new Color32(10, 21, 37, 255);
        private static readonly Color Surface = new Color32(19, 38, 58, 245);
        private static readonly Color Muted = new Color32(158, 183, 202, 255);
        private static readonly Color White = new Color32(245, 243, 233, 255);
        private static readonly Color Gold = HeroCenterCatalog.RarityColor(ItemRarity.Legendary);
        private readonly System.Random random = new System.Random();
        private readonly List<UnityEngine.UI.Button> chestButtons = new List<UnityEngine.UI.Button>();
        private readonly Dictionary<string, UnityEngine.UI.Image> itemBorders = new Dictionary<string, UnityEngine.UI.Image>();
        private readonly Dictionary<string, TMP_Text> itemStates = new Dictionary<string, TMP_Text>();
        private HeroProfile profile;
        private RectTransform safe, body, heroRect, inventoryContent, details, modal, modalCard, toast;
        private const int TrainingPage = 3;
        private static readonly string[] PageNames = { "Hero Center", "Customize", "Shop", "Training" };
        private readonly RectTransform[] pages = new RectTransform[PageNames.Length];
        private readonly UnityEngine.UI.Graphic[] navFaces = new UnityEngine.UI.Graphic[PageNames.Length];
        private readonly TMP_Text[] navLabels = new TMP_Text[PageNames.Length];
        private TMP_Text powerTrainingStatus, goldTrainingStatus;
        private UnityEngine.UI.Button trainPower, trainGold;
        private readonly TMP_Text[] slotLabels = new TMP_Text[3];
        private readonly UnityEngine.UI.Image[] slotIcons = new UnityEngine.UI.Image[3];
        private readonly TMP_Text[] categoryLabels = new TMP_Text[3];
        private TMP_Text goldText, gemsText, title, heroName, powerText, ownedText, dailyText;
        private TMP_Text adventureText, chapterText, collectionText;
        private static bool openTraining;
        private int adventureStage;
        private bool freshAttempt;
        private HeroPreview preview;
        private UnityEngine.UI.GridLayoutGroup inventoryGrid;
        private HeroEquipment selected;
        private EquipmentSlot category;
        private int page;
        private bool openingChest, loading;
        private Rect lastSafeArea;
        private UnityEngine.UI.RawImage gallery;
        private Vector2 lastScreen;
        private Coroutine toastRoutine;
        public HeroProfile Profile => profile;
        public HeroCenterCatalog Catalog => catalog;
        public int ActivePage => page;
        public bool OpeningChest => openingChest;

        public void Configure(HeroCenterCatalog source) => catalog = source;
        private IEnumerator Start()
        {
            BuildInterface();
            if (openTraining)
            {
                openTraining = false;
                ShowPage(TrainingPage);
            }
            // CanvasScaler resolves its scale in Update. Rebuild SDF vertex scale after that first frame.
            yield return null;
            Canvas.ForceUpdateCanvases();
            foreach (TMP_Text text in safe.GetComponentsInChildren<TMP_Text>())
            {
                text.ForceMeshUpdate(true, true);
                text.SetAllDirty();
            }
        }
        public void BuildPreview() => BuildInterface();

        private void BuildInterface()
        {
            if (catalog == null) catalog = HeroCenterCatalog.Load();
            if (catalog == null) throw new InvalidOperationException("Hero Center catalog is missing. Run Tower Trials > Set Up Hero Center.");
            // Clean previews saved by the earlier editor layout; new stages belong to MenuPresentation.
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                GameObject legacy = transform.GetChild(i).gameObject;
                if (legacy.name != "HeroPreviewStage") continue;
                legacy.SetActive(false);
                if (Application.isPlaying) Destroy(legacy); else DestroyImmediate(legacy);
            }
            Transform previous = transform.Find("MenuPresentation");
            if (previous != null)
            {
                previous.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(previous.gameObject); else DestroyImmediate(previous.gameObject);
            }
            profile = HeroProfile.Load(catalog);
            chestButtons.Clear(); itemBorders.Clear(); itemStates.Clear();
            openingChest = false; loading = false;
            GamePreferences.Apply();
            var presentation = new GameObject("MenuPresentation").transform;
            presentation.SetParent(transform, false);
            var canvasObject = new GameObject("HeroCenterCanvas", typeof(RectTransform), typeof(Canvas),
                typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
            canvasObject.transform.SetParent(presentation, false);
            var canvas = canvasObject.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<UnityEngine.UI.CanvasScaler>();
            GameUi.ConfigureScaler(scaler);
            RectTransform root = canvasObject.GetComponent<RectTransform>();
            Panel("Midnight", root, Vector2.zero, Vector2.one, Ink);
            if (catalog.background != null)
            {
                gallery = Rect("AncientChasm", root, Vector2.zero, Vector2.one).gameObject.AddComponent<UnityEngine.UI.RawImage>();
                gallery.texture = catalog.background;
                gallery.color = new Color(0.88f, 0.92f, 1, 0.86f);
                gallery.raycastTarget = false;
            }
            var shade = Rect("ValleyShade", root, Vector2.zero, Vector2.one).gameObject.AddComponent<GameUiShape>();
            shade.Configure(GameUiShape.Shape.Shade, Ink);
            shade.raycastTarget = false;
            safe = Rect("SafeArea", root, Vector2.zero, Vector2.one);
            BuildWallet();
            title = Label("ScreenTitle", safe, "Hero Center", 76, White, GameTextRole.Display);
            Place(title.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(48, -172), new Vector2(980, 128));
            title.rectTransform.anchorMax = Vector2.one; title.rectTransform.sizeDelta = new Vector2(-96, 128);
            title.rectTransform.anchoredPosition = new Vector2(48, -172);
            title.textWrappingMode = TextWrappingModes.NoWrap;
            body = Rect("Pages", safe, new Vector2(0.045f, 0.115f), new Vector2(0.955f, 0.807f));
            heroRect = Rect("InteractiveHeroPortrait", body, new Vector2(0.01f, 0.33f), new Vector2(0.99f, 1.015f));
            var portrait = heroRect.gameObject.AddComponent<UnityEngine.UI.RawImage>(); portrait.raycastTarget = true;
            preview = heroRect.gameObject.AddComponent<HeroPreview>();
            for (int i = 0; i < pages.Length; i++) pages[i] = Rect(PageNames[i].Replace(" ", ""), body, Vector2.zero, Vector2.one);
            BuildHome(); BuildCustomize(); BuildShop(); BuildTraining(); BuildNavigation();
            modal = Panel("ModalOverlay", root, Vector2.zero, Vector2.one, new Color(0.015f, 0.025f, 0.05f, 0.94f));
            modal.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            var modalSafe = Rect("ModalSafeArea", modal, Vector2.zero, Vector2.one);
            modalCard = Panel("ModalCard", modalSafe, new Vector2(0.055f, 0.11f), new Vector2(0.945f, 0.89f), Surface);
            Frame(modalCard, new Color32(79, 105, 126, 255));
            modal.gameObject.SetActive(false);
            toast = Panel("Notification", safe, new Vector2(0.08f, 0), new Vector2(0.92f, 0), Surface);
            toast.pivot = new Vector2(0.5f, 0); toast.sizeDelta = new Vector2(0, 76); toast.anchoredPosition = new Vector2(0, 198);
            Label("Message", toast, "", 28, White).alignment = TextAlignmentOptions.Center;
            toast.gameObject.SetActive(false);
            if (Application.isPlaying && EventSystem.current == null)
            {
                var events = new GameObject("MenuEventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
                events.transform.SetParent(presentation, false);
                events.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
            lastScreen = Vector2.zero;
            UpdateSafeArea(); Canvas.ForceUpdateCanvases();
            preview.Configure(portrait, catalog, profile, presentation);
            ShowPage(0); RefreshWallet();
        }

        private void BuildWallet()
        {
            RectTransform header = Panel("PlayerAndWallet", safe, new Vector2(0, 1), Vector2.one, new Color(0.025f, 0.065f, 0.11f, 0.87f));
            header.pivot = new Vector2(0.5f, 1); header.sizeDelta = new Vector2(0, 156); header.anchoredPosition = Vector2.zero;
            var crest = Icon("ProfileCrest", header, catalog.heroIcon, new Vector2(0.04f, 0.23f), new Vector2(0.12f, 0.77f));
            var player = Label("PlayerLevel", header, "HERO\nLevel " + profile.level, 26, White, GameTextRole.Action);
            Fit(player.rectTransform, new Vector2(0.14f, 0.18f), new Vector2(0.30f, 0.84f));
            goldText = Wallet(header, "Gold", catalog.goldIcon, new Vector2(0.315f, 0.02f), new Vector2(0.58f, 0.98f));
            gemsText = Wallet(header, "Gems", catalog.gemIcon, new Vector2(0.60f, 0.02f), new Vector2(0.835f, 0.98f));
            var settings = FlatControl("Settings", header, ShowSettings);
            Fit(settings.GetComponent<RectTransform>(), new Vector2(0.85f, 0.02f), new Vector2(0.99f, 0.98f));
            Icon("SettingsIcon", settings.transform, catalog.settingsIcon, Vector2.one * 0.18f, Vector2.one * 0.82f);
        }

        private TMP_Text Wallet(Transform parent, string name, Sprite sprite, Vector2 min, Vector2 max)
        {
            var button = FlatControl(name + "Wallet", parent, () => ShowPage(2));
            Fit(button.GetComponent<RectTransform>(), min, max);
            Icon(name + "Icon", button.transform, sprite, new Vector2(0.05f, 0.18f), new Vector2(0.29f, 0.82f));
            TMP_Text value = Label(name + "Amount", button.transform, "", 32, White, GameTextRole.Number);
            value.alignment = TextAlignmentOptions.MidlineRight;
            value.enableAutoSizing = true; value.fontSizeMin = 17; value.fontSizeMax = 36;
            value.textWrappingMode = TextWrappingModes.NoWrap;
            Fit(value.rectTransform, new Vector2(0.32f, 0.05f), new Vector2(0.90f, 0.95f));
            return value;
        }

        private void BuildHome()
        {
            RectTransform home = pages[0];
            chapterText = Label("Chapter", home, "", 32, Gold, GameTextRole.Action,
                new Vector2(0, 0.965f), new Vector2(0.76f, 1.026f));
            GameUiTheme.Crown(home, new Vector2(0.82f, 0.995f), Vector2.zero, 43);
            collectionText = Label("CrownTotal", home, "", 32, GameUiTheme.CrownGold, GameTextRole.Number,
                new Vector2(0.85f, 0.965f), new Vector2(1, 1.026f));
            chapterText.alignment = TextAlignmentOptions.MidlineLeft;
            collectionText.alignment = TextAlignmentOptions.MidlineRight;
            heroName = Label("EquippedHeroName", home, "", 46, White, GameTextRole.Display);
            heroName.alignment = TextAlignmentOptions.Center;
            Fit(heroName.rectTransform, new Vector2(0.12f, 0.302f), new Vector2(0.88f, 0.35f));
            powerText = Label("CollectionPower", home, "", 29, White);
            powerText.enableAutoSizing = true; powerText.fontSizeMin = 21; powerText.fontSizeMax = 29;
            powerText.textWrappingMode = TextWrappingModes.NoWrap;
            powerText.alignment = TextAlignmentOptions.Center;
            Fit(powerText.rectTransform, new Vector2(0.05f, 0.267f), new Vector2(0.95f, 0.301f));
            var training = MakeButton("PowerTraining", home, "Train power\n+20%", ShowPowerTraining, false, 28);
            Fit((RectTransform)training.transform, new Vector2(0.005f, 0.80f), new Vector2(0.195f, 0.92f));
            var goldTraining = MakeButton("GoldTraining", home, "Train gold\n+10%", ShowGoldTraining, false, 28);
            Fit((RectTransform)goldTraining.transform, new Vector2(0.005f, 0.67f), new Vector2(0.195f, 0.79f));
            var daily = MakeButton("DailyGift", home, "", ClaimDaily, false);
            Fit(daily.GetComponent<RectTransform>(), new Vector2(0.81f, 0.79f), new Vector2(0.995f, 0.93f));
            Icon("DailyGiftIcon", daily.transform, catalog.dailyIcon, new Vector2(0.26f, 0.36f), new Vector2(0.74f, 0.92f));
            dailyText = Label("DailyGiftLabel", daily.transform, "Daily gift", 24, Gold, GameTextRole.Action);
            dailyText.alignment = TextAlignmentOptions.Center;
            Fit(dailyText.rectTransform, new Vector2(0.02f, 0.04f), new Vector2(0.98f, 0.34f));
            for (int i = 0; i < 3; i++)
            {
                var slot = (EquipmentSlot)i;
                var button = MakeButton(slot + "Shortcut", home, "", () => { ShowPage(1); ShowCategory(slot); }, false);
                Fit(button.GetComponent<RectTransform>(), new Vector2(i / 3f + 0.008f, 0.139f), new Vector2((i + 1) / 3f - 0.008f, 0.254f));
                slotIcons[i] = Icon("EquippedIcon", button.transform, null, new Vector2(0.025f, 0.16f), new Vector2(0.34f, 0.85f));
                slotLabels[i] = Label("EquippedName", button.transform, "", 25, White, GameTextRole.Action);
                Fit(slotLabels[i].rectTransform, new Vector2(0.37f, 0.05f), new Vector2(0.96f, 0.95f));
            }
            var journey = MakeButton("Journey", home, "Journey", ShowJourney, false, 35);
            Fit(journey.GetComponent<RectTransform>(), new Vector2(0.008f, 0.008f), new Vector2(0.32f, 0.112f));
            var adventure = MakeButton("Adventure", home, "Adventure", StartAdventure, true, 38);
            adventureText = adventure.GetComponentInChildren<TMP_Text>();
            Fit(adventure.GetComponent<RectTransform>(), new Vector2(0.34f, 0.008f), new Vector2(0.992f, 0.112f));
        }

        private void BuildCustomize()
        {
            RectTransform panel = Panel("Armory", pages[1], Vector2.zero, new Vector2(1, 0.47f), new Color32(10, 25, 43, 250));
            Frame(panel, new Color32(49, 77, 101, 255));
            for (int i = 0; i < 3; i++)
            {
                EquipmentSlot slot = (EquipmentSlot)i;
                var tab = MakeButton("Category" + slot, panel, i == 0 ? "Skins" : i == 1 ? "Armor" : "Weapons", () => ShowCategory(slot), false, 30);
                Fit(tab.GetComponent<RectTransform>(), new Vector2(i / 3f + 0.012f, 0.75f), new Vector2((i + 1) / 3f - 0.012f, 0.99f));
                categoryLabels[i] = tab.GetComponentInChildren<TMP_Text>();
            }
            RectTransform scrollRoot = Rect("EquipmentScroll", panel, new Vector2(0.025f, 0.21f), new Vector2(0.975f, 0.72f));
            var scroll = scrollRoot.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            RectTransform viewport = Panel("Viewport", scrollRoot, Vector2.zero, Vector2.one, Color.white);
            viewport.gameObject.AddComponent<UnityEngine.UI.Mask>().showMaskGraphic = false;
            inventoryContent = Rect("Content", viewport, new Vector2(0, 1), Vector2.one);
            inventoryContent.pivot = new Vector2(0.5f, 1);
            var grid = inventoryContent.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            inventoryGrid = grid;
            grid.cellSize = new Vector2(280, 242); grid.spacing = new Vector2(17, 17);
            grid.padding = new RectOffset(10, 10, 8, 8);
            grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount; grid.constraintCount = 3;
            var fitter = inventoryContent.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            scroll.viewport = viewport; scroll.content = inventoryContent; scroll.horizontal = false;
            scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped; scroll.scrollSensitivity = 35;
            RectTransform track = Panel("InventoryScrollTrack", panel, new Vector2(0.979f, 0.21f), new Vector2(0.993f, 0.72f), new Color32(30, 53, 64, 255));
            var scrollbar = track.gameObject.AddComponent<UnityEngine.UI.Scrollbar>();
            RectTransform handle = Panel("ScrollHandle", track, Vector2.zero, Vector2.one, new Color32(169, 148, 105, 255));
            scrollbar.handleRect = handle; scrollbar.targetGraphic = handle.GetComponent<UnityEngine.UI.Image>();
            scrollbar.direction = UnityEngine.UI.Scrollbar.Direction.BottomToTop;
            scrollbar.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
            scroll.verticalScrollbar = scrollbar;
            scroll.verticalScrollbarVisibility = UnityEngine.UI.ScrollRect.ScrollbarVisibility.AutoHide;
            details = Rect("SelectedEquipment", panel, new Vector2(0.025f, 0.015f), new Vector2(0.975f, 0.195f));
            ownedText = Label("OwnedCount", pages[1], "", 27, White);
            ownedText.alignment = TextAlignmentOptions.Center;
            Fit(ownedText.rectTransform, new Vector2(0.04f, 0.475f), new Vector2(0.96f, 0.52f));
        }

        private void BuildShop()
        {
            var intro = Label("ChestExplanation", pages[2], "Chests give you a missing item from the rolled rarity.\nComplete that tier and repeats pay gold.", 32, White);
            Fit(intro.rectTransform, new Vector2(0.015f, 0.89f), new Vector2(0.985f, 1.05f));
            for (int i = 0; i < catalog.chests.Length; i++)
            {
                HeroChest chest = catalog.chests[i];
                Color color = HeroCenterCatalog.RarityColor(chest.rarity);
                int column = i % 2, row = i / 2;
                RectTransform card = Panel(chest.id, pages[2], new Vector2(column * 0.51f, 0.455f - row * 0.43f),
                    new Vector2(column * 0.51f + 0.49f, 0.865f - row * 0.43f), Surface);
                Frame(card, color);
                Label("ChestRarity", card, chest.rarity.ToString().ToUpperInvariant(), 24, color, GameTextRole.Action,
                    new Vector2(0.08f, 0.88f), new Vector2(0.92f, 0.97f));
                Icon("ChestArt", card, chest.icon, new Vector2(0.15f, 0.56f), new Vector2(0.85f, 0.89f));
                TMP_Text name = Label("ChestName", card, chest.title, 34, White, GameTextRole.Display,
                    new Vector2(0.05f, 0.455f), new Vector2(0.95f, 0.55f));
                name.alignment = TextAlignmentOptions.Center;
                var open = MakeButton("Open_" + chest.id, card, chest.price.ToString("N0", CultureInfo.InvariantCulture), () => OpenChest(chest.id), true, 32);
                Fit(open.GetComponent<RectTransform>(), new Vector2(0.10f, 0.16f), new Vector2(0.90f, 0.44f));
                TMP_Text cost = open.GetComponentInChildren<TMP_Text>(); Fit(cost.rectTransform, new Vector2(0.30f, 0), new Vector2(0.95f, 1));
                Icon("Currency", open.transform, chest.costsGems ? catalog.gemIcon : catalog.goldIcon, new Vector2(0.1f, 0.20f), new Vector2(0.29f, 0.80f));
                chestButtons.Add(open);
                var odds = Label("DropRates", card, chest.Odds, 32, Muted, GameTextRole.Body,
                    new Vector2(0.035f, 0.015f), new Vector2(0.965f, 0.145f));
                odds.alignment = TextAlignmentOptions.Center;
                odds.enableAutoSizing = true; odds.fontSizeMin = 24; odds.fontSizeMax = 32;
            }
        }

        private void BuildTraining()
        {
            BuildTrainingCard("Power", catalog.Find(profile.weapon).icon, $"Gain {HeroProfile.PowerUpgradePercent}% base power per rank. Takes effect on a fresh attempt.",
                0.52f, () => UpgradePower(), out powerTrainingStatus, out trainPower);
            BuildTrainingCard("Gold", catalog.goldIcon, $"Earn {HeroProfile.GoldUpgradePercent}% more gold per rank from kills and first clears. Applies immediately.",
                0.04f, () => UpgradeGold(), out goldTrainingStatus, out trainGold);
        }

        private void BuildTrainingCard(string name, Sprite icon, string description, float bottom,
            UnityEngine.Events.UnityAction upgrade, out TMP_Text status, out UnityEngine.UI.Button button)
        {
            var card = Panel(name + "TrainingCard", pages[TrainingPage], new Vector2(0.015f, bottom), new Vector2(0.985f, bottom + 0.435f), Surface);
            Frame(card, new Color32(79, 105, 126, 255));
            var image = Icon(name + "Icon", card, icon, new Vector2(0.055f, 0.68f), new Vector2(0.19f, 0.90f));
            if (name == "Power") CrossedSwords(image);
            Label("Heading", card, name + " training", 48, White, GameTextRole.Display, new Vector2(0.22f, 0.66f),
                new Vector2(0.95f, 0.92f)).alignment = TextAlignmentOptions.MidlineLeft;
            status = Label("RankAndBonus", card, "", 32, Gold, GameTextRole.Number, new Vector2(0.07f, 0.49f), new Vector2(0.94f, 0.65f));
            Label("Effect", card, description, 29, Muted, GameTextRole.Body, new Vector2(0.07f, 0.29f), new Vector2(0.94f, 0.49f));
            button = MakeButton("Train" + name + "Rank", card, "", upgrade, true, 32);
            Fit(button.GetComponent<RectTransform>(), new Vector2(0.07f, 0.055f), new Vector2(0.93f, 0.26f));
        }

        private void RefreshTraining()
        {
            powerTrainingStatus.text = "Rank " + profile.powerRank + "    Power " + GameUiTheme.Number(profile.CombatStartingPower(catalog)) +
                (profile.powerRank < HeroProfile.MaxPowerRank ? "  >  " + GameUiTheme.Number(profile.NextCombatStartingPower(catalog)) : "");
            goldTrainingStatus.text = "Rank " + profile.goldRank + "   /   Gold income +" + profile.GoldBonusPercent + "%";
            SetTrainingOffer(trainPower, profile.powerRank >= HeroProfile.MaxPowerRank, profile.PowerUpgradeCost);
            SetTrainingOffer(trainGold, profile.goldRank >= HeroProfile.MaxGoldRank, profile.GoldUpgradeCost);
        }

        private void SetTrainingOffer(UnityEngine.UI.Button button, bool maximum, int cost)
        {
            button.interactable = !maximum && profile.gold >= cost;
            button.GetComponentInChildren<TMP_Text>().text = maximum ? "Maximum rank" : "Train / " + GameUiTheme.Number(cost) + " gold";
        }

        private static UnityEngine.UI.Button FlatControl(string name, Transform parent, UnityEngine.Events.UnityAction action)
        {
            var surface = Panel(name, parent, Vector2.zero, Vector2.one, Color.white);
            var button = surface.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = surface.GetComponent<UnityEngine.UI.Image>();
            button.targetGraphic.raycastTarget = true;
            var colors = button.colors;
            colors.normalColor = Color.clear;
            colors.selectedColor = colors.highlightedColor = new Color32(69, 98, 113, 155);
            colors.pressedColor = new Color32(92, 122, 132, 190);
            button.colors = colors;
            button.onClick.AddListener(GameAudio.Click);
            button.onClick.AddListener(action);
            return button;
        }

        private static void CrossedSwords(UnityEngine.UI.Image icon)
        {
            icon.enabled = false;
            var blades = Rect("Swords", icon.transform, Vector2.zero, Vector2.one).gameObject.AddComponent<GameUiShape>();
            blades.Configure(GameUiShape.Shape.Blades, GameUiTheme.CrownGold);
            blades.raycastTarget = false;
        }

        private void BuildNavigation()
        {
            RectTransform nav = Panel("BottomNavigation", safe, Vector2.zero, new Vector2(1, 0), new Color32(8, 19, 34, 255));
            nav.pivot = new Vector2(0.5f, 0); nav.sizeDelta = new Vector2(0, 176); nav.anchoredPosition = Vector2.zero;
            Frame(nav, new Color32(47, 69, 88, 255));
            int[] order = { 0, TrainingPage, 1, 2 };
            Sprite[] icons = { catalog.heroIcon, catalog.Find(profile.weapon).icon, catalog.armorIcon, catalog.shopIcon };
            for (int i = 0; i < order.Length; i++)
            {
                int targetPage = order[i];
                string name = PageNames[targetPage];
                var button = FlatControl("GoTo" + name.Replace(" ", ""), nav, () => ShowPage(targetPage));
                Panel("ActiveTab", button.transform, new Vector2(0.10f, 1), new Vector2(0.90f, 1), GameUiTheme.CrownGold).offsetMin = Vector2.down * 5;
                Fit(button.GetComponent<RectTransform>(), new Vector2((float)i / order.Length + 0.009f, 0.04f), new Vector2((i + 1f) / order.Length - 0.009f, 0.96f));
                navFaces[targetPage] = button.targetGraphic;
                var icon = Icon("TabIcon", button.transform, icons[i], new Vector2(0.35f, 0.43f), new Vector2(0.65f, 0.91f));
                if (targetPage == TrainingPage) CrossedSwords(icon);
                var label = Label("TabLabel", button.transform, name, 31, White, GameTextRole.Action);
                navLabels[targetPage] = label;
                label.alignment = TextAlignmentOptions.Center;
                Fit(label.rectTransform, new Vector2(0.02f, 0.045f), new Vector2(0.98f, 0.39f));
            }
        }

        public void ShowPage(int index)
        {
            if (openingChest || loading) return;
            page = Mathf.Clamp(index, 0, pages.Length - 1);
            for (int i = 0; i < pages.Length; i++)
            {
                pages[i].gameObject.SetActive(i == page);
                bool active = i == page;
                navLabels[i].color = active ? GameUiTheme.CrownGold : Muted;
                navFaces[i].transform.Find("ActiveTab").gameObject.SetActive(active);
                var button = navFaces[i].GetComponent<UnityEngine.UI.Button>();
                var palette = button.colors;
                palette.normalColor = active ? new Color32(25, 49, 62, 255) : Color.clear;
                button.colors = palette;
            }
            title.text = PageNames[page];
            title.alignment = TextAlignmentOptions.MidlineLeft;
            title.enableAutoSizing = true; title.fontSizeMin = 42; title.fontSizeMax = 74;
            bool showPortrait = page == 0 || page == 1;
            heroRect.gameObject.SetActive(showPortrait);
            if (showPortrait)
            {
                Fit(heroRect, new Vector2(0.01f, page == 0 ? 0.363f : 0.52f), new Vector2(0.99f, 1.02f));
                preview.Show(catalog, profile); Canvas.ForceUpdateCanvases(); preview.Resize();
            }
            if (page == 1) ShowCategory(category);
            if (page == 0) RefreshHome();
            if (page == TrainingPage) RefreshTraining();
        }

        public void ShowCategory(EquipmentSlot slot)
        {
            category = slot;
            for (int i = 0; i < categoryLabels.Length; i++) categoryLabels[i].color = i == (int)slot ? Gold : Muted;
            ClearChildren(inventoryContent); itemBorders.Clear(); itemStates.Clear();
            var items = new List<HeroEquipment>();
            foreach (HeroEquipment item in catalog.equipment) if (item.slot == slot) items.Add(item);
            items.Sort((a, b) => { int ownership = profile.Owns(b.id).CompareTo(profile.Owns(a.id)); return ownership == 0 ? a.rarity.CompareTo(b.rarity) : ownership; });
            foreach (HeroEquipment item in items)
            {
                Color color = HeroCenterCatalog.RarityColor(item.rarity);
                var button = MakeButton("Item_" + item.id, inventoryContent, "", () => SelectEquipment(item.id), false);
                RectTransform rect = button.GetComponent<RectTransform>();
                var edge = Frame(rect, color); itemBorders[item.id] = edge;
                Icon("EquipmentArt", rect, item.icon, new Vector2(0.18f, 0.39f), new Vector2(0.82f, 0.975f));
                var caption = Label("EquipmentName", rect, item.title, 30, White, GameTextRole.Action, new Vector2(0.04f, 0.19f), new Vector2(0.96f, 0.41f));
                caption.alignment = TextAlignmentOptions.Center;
                caption.enableAutoSizing = true; caption.fontSizeMin = 21; caption.fontSizeMax = 30;
                caption.textWrappingMode = TextWrappingModes.NoWrap;
                var state = Label("Ownership", rect, "", 25, Color.Lerp(color, White, 0.35f), GameTextRole.Body, new Vector2(0.02f, 0.018f), new Vector2(0.98f, 0.205f));
                state.enableAutoSizing = true; state.fontSizeMin = 19; state.fontSizeMax = 25;
                state.textWrappingMode = TextWrappingModes.NoWrap;
                state.alignment = TextAlignmentOptions.Center; itemStates[item.id] = state;
            }
            inventoryContent.anchoredPosition = Vector2.zero;
            Canvas.ForceUpdateCanvases();
            UpdateInventoryLayout();
            ownedText.text = profile.owned.Count + " / " + catalog.equipment.Length + " items unlocked  |  Drag hero to rotate";
            SelectEquipment(profile.Equipped(slot));
        }

        public void SelectEquipment(string id)
        {
            selected = catalog.Find(id);
            if (selected == null) return;
            RefreshItemStates(); ClearChildren(details);
            Color color = HeroCenterCatalog.RarityColor(selected.rarity);
            Label("SelectionName", details, selected.title, 31, White, GameTextRole.Action, new Vector2(0.015f, 0.46f), new Vector2(0.65f, 1));
            var comparison = Label("SelectionDescription", details, selected.rarity + "  /  " +
                (selected.PowerBonusPercent > 0 ? selected.PowerBonusLabel + " when equipped" : selected.description),
                23, color, GameTextRole.Body, new Vector2(0.015f, 0.02f), new Vector2(0.65f, 0.48f));
            bool owned = profile.Owns(selected.id), equipped = profile.Equipped(selected.slot) == selected.id;
            var action = MakeButton("EquipSelection", details, equipped ? "Equipped" : owned ? "Equip" : "Find in chests", () =>
            {
                if (!profile.Owns(selected.id)) { ShowPage(2); return; }
                Equip(selected.id);
            }, owned && !equipped, 30);
            Fit(action.GetComponent<RectTransform>(), new Vector2(0.68f, 0.04f), new Vector2(0.985f, 0.96f));
            action.interactable = !equipped;
            HeroProfile sample = JsonUtility.FromJson<HeroProfile>(JsonUtility.ToJson(profile));
            if (selected.slot == EquipmentSlot.Skin) sample.skin = selected.id;
            else if (selected.slot == EquipmentSlot.Armor) sample.armor = selected.id;
            else sample.weapon = selected.id;
            if (selected.slot != EquipmentSlot.Skin)
            {
                if (!sample.Owns(selected.id)) sample.owned.Add(selected.id);
                comparison.text = selected.rarity + (selected.PowerBonusPercent == 0 ? "" : " +" + selected.PowerBonusPercent + "%") + "    Power " + GameUiTheme.Number(profile.CombatStartingPower(catalog)) +
                    "  >  " + GameUiTheme.Number(sample.CombatStartingPower(catalog));
                comparison.enableAutoSizing = true; comparison.fontSizeMin = 18; comparison.fontSizeMax = 27;
            }
            preview.Show(catalog, sample);
        }

        public bool Equip(string id)
        {
            HeroEquipment item = catalog.Find(id);
            if (!profile.TryEquip(item)) return false;
            profile.Save();
            if (page != 2) preview.Show(catalog, profile);
            RefreshHome();
            if (page == 1) SelectEquipment(id);
            return true;
        }

        private void RefreshItemStates()
        {
            foreach (var pair in itemStates)
            {
                HeroEquipment item = catalog.Find(pair.Key);
                pair.Value.text = profile.Equipped(item.slot) == item.id ? "EQUIPPED" : profile.Owns(item.id) ? item.rarity + "  /  Owned" : item.rarity + "  /  Locked";
                itemBorders[pair.Key].color = selected != null && selected.id == pair.Key ? Gold : HeroCenterCatalog.RarityColor(item.rarity);
            }
        }

        private void RefreshWallet()
        {
            goldText.text = profile.gold.ToString("N0", CultureInfo.InvariantCulture);
            gemsText.text = profile.gems.ToString("N0", CultureInfo.InvariantCulture);
            for (int i = 0; i < chestButtons.Count; i++)
            {
                HeroChest chest = catalog.chests[i];
                chestButtons[i].interactable = !openingChest && (chest.costsGems ? profile.gems : profile.gold) >= chest.price;
            }
            RefreshHome();
            if (page == TrainingPage) RefreshTraining();
        }

        private void RefreshHome()
        {
            HeroEquipment skin = catalog.Find(profile.skin);
            heroName.text = skin.title;
            powerText.text = "POWER " + GameUiTheme.Number(profile.CombatStartingPower(catalog)) +
                (profile.EquipmentBonusPercent(catalog) > 0 ? "   /   GEAR +" + profile.EquipmentBonusPercent(catalog) + "%" : "") + "   /   RANK " + profile.powerRank +
                "   /   " + profile.completedStages.Count + " OF " + CampaignConfig.StageCount + " KEEPS";
            RunSave run = GameSave.Read<RunSave>("TowerTrials.Run.v1", value => RunSave.SupportsVersion(value.version));
            bool finished = run?.clearedMasks != null && run.clearedMasks.Length == CampaignConfig.TowersPerStage &&
                Array.TrueForAll(run.clearedMasks, mask => mask == 7);
            adventureStage = run == null || finished ? profile.HighestUnlockedStage :
                Mathf.Clamp(run.stageIndex, 0, profile.HighestUnlockedStage);
            freshAttempt = run == null || finished || run.failed || run.startingPower != profile.CombatStartingPower(catalog);
            if (page == 0)
            {
                title.text = CampaignConfig.KeepName(adventureStage);
                title.alignment = TextAlignmentOptions.BottomLeft;
            }
            chapterText.text = CampaignConfig.Chapter(adventureStage) + "   /   Keep " + (adventureStage + 1).ToString("00");
            chapterText.color = GameUiTheme.ChapterColors[adventureStage / 6];
            collectionText.text = profile.TotalCrowns + " / 120";
            adventureText.text = finished ? (profile.completedStages.Count == CampaignConfig.StageCount ? "Replay keep" : "Next keep") :
                run == null ? "Begin adventure" : freshAttempt ? "Restart keep" : "Resume keep";
            for (int i = 0; i < 3; i++)
            {
                HeroEquipment item = catalog.Find(profile.Equipped((EquipmentSlot)i));
                slotLabels[i].text = "<color=#9EB7CA>" + ((EquipmentSlot)i).ToString().ToUpperInvariant() + "</color>\n" + item.title;
                slotIcons[i].sprite = item.icon;
                slotIcons[i].color = Color.white;
            }
            dailyText.text = profile.CanClaimDaily(DateTime.UtcNow) ? "Daily gift" : "Claimed";
        }

        public void OpenChest(string id)
        {
            if (openingChest || loading || !Application.isPlaying) return;
            HeroChest chest = Array.Find(catalog.chests, entry => entry.id == id);
            if (!profile.TryOpenChest(catalog, chest, random, out HeroEquipment reward, out bool duplicate, out int compensation))
            { Notify("Not enough " + (chest != null && chest.costsGems ? "gems" : "gold") + ". Clear keeps or claim your daily gift to earn more."); return; }
            openingChest = true; profile.Save(); RefreshWallet();
            StartCoroutine(RevealReward(reward, duplicate, compensation));
        }

        private IEnumerator RevealReward(HeroEquipment reward, bool duplicate, int compensation)
        {
            ClearChildren(modalCard); modal.gameObject.SetActive(true);
            Color color = HeroCenterCatalog.RarityColor(reward.rarity);
            Frame(modalCard, color);
            Label("LootRarity", modalCard, reward.rarity.ToString().ToUpperInvariant(), 37, color, GameTextRole.Action, new Vector2(0.06f, 0.85f), new Vector2(0.94f, 0.94f)).alignment = TextAlignmentOptions.Center;
            var art = Icon("RewardArt", modalCard, reward.icon, new Vector2(0.15f, 0.36f), new Vector2(0.85f, 0.84f));
            Label("LootName", modalCard, reward.title, 52, White, GameTextRole.Display, new Vector2(0.04f, 0.29f), new Vector2(0.96f, 0.39f)).alignment = TextAlignmentOptions.Center;
            Label("LootStatus", modalCard, duplicate ? "Already owned  /  +" + compensation + " gold" :
                "NEW " + reward.slot.ToString().ToUpperInvariant() + (reward.PowerBonusPercent > 0 ? "  /  " + reward.PowerBonusLabel.ToUpperInvariant() : " UNLOCKED"),
                28, color, GameTextRole.Action, new Vector2(0.04f, 0.22f), new Vector2(0.96f, 0.29f)).alignment = TextAlignmentOptions.Center;
            var equip = MakeButton("EquipReward", modalCard, "Equip now", () => { Equip(reward.id); CloseModal(); ShowPage(1); ShowCategory(reward.slot); }, true, 34);
            Fit(equip.GetComponent<RectTransform>(), new Vector2(0.12f, 0.115f), new Vector2(0.88f, 0.205f));
            var close = MakeButton("Continue", modalCard, "Continue", CloseModal, false, 30);
            Fit(close.GetComponent<RectTransform>(), new Vector2(0.24f, 0.025f), new Vector2(0.76f, 0.10f));
            equip.interactable = close.interactable = false;
            float time = 0;
            while (time < 0.5f)
            {
                time += Time.unscaledDeltaTime;
                float t = Mathf.Clamp01(time / 0.5f);
                art.transform.localScale = GamePreferences.ReducedMotion ? Vector3.one : Vector3.one * Mathf.Lerp(0.45f, 1, 1 - Mathf.Pow(1 - t, 3));
                yield return null;
            }
            openingChest = false; equip.interactable = close.interactable = true; RefreshWallet();
        }

        private void ClaimDaily()
        {
            if (!profile.TryClaimDaily(DateTime.UtcNow)) { Notify("Today's gift is claimed. A new gift arrives tomorrow."); return; }
            profile.Save(); RefreshWallet(); Notify("Daily gift claimed: +300 gold and +15 gems.");
        }

        public bool UpgradePower()
        {
            if (!profile.TryUpgradePower()) return false;
            profile.Save();
            RefreshWallet();
            return true;
        }

        public void ShowPowerTraining()
        {
            if (openingChest || loading) return;
            ClearChildren(modalCard); modal.gameObject.SetActive(true);
            bool maximum = profile.powerRank >= HeroProfile.MaxPowerRank;
            GameUi.Label("TrainingTitle", modalCard, "Power training", 60, White,
                new Vector2(0.07f, 0.83f), new Vector2(0.93f, 0.96f), GameTextRole.Display);
            GameUi.Label("TrainingPower", modalCard, "STARTING POWER\n" + GameUiTheme.Number(profile.CombatStartingPower(catalog)) +
                (maximum ? "\nMaximum rank" : "  >  " + GameUiTheme.Number(profile.NextCombatStartingPower(catalog)) + "\n+20% training / gear included"),
                42, Gold, new Vector2(0.08f, 0.57f), new Vector2(0.92f, 0.80f), GameTextRole.Number);
            GameUi.Label("TrainingExplanation", modalCard,
                "Training is permanent. Restart your keep to use your new starting power.\n\nEnemy powers stay fixed. Earn gold from kills, even on failed attempts.",
                32, Muted, new Vector2(0.08f, 0.32f), new Vector2(0.92f, 0.56f));
            var upgrade = MakeButton("UpgradePower", modalCard, maximum ? "Maximum rank" :
                "Train / " + GameUiTheme.Number(profile.PowerUpgradeCost) + " gold", () =>
                { if (UpgradePower()) ShowPowerTraining(); }, true, 34);
            upgrade.interactable = !maximum && profile.gold >= profile.PowerUpgradeCost;
            Fit((RectTransform)upgrade.transform, new Vector2(0.10f, 0.18f), new Vector2(0.90f, 0.29f));
            GameUi.Label("TrainingWallet", modalCard, "Your gold: " + GameUiTheme.Number(profile.gold) +
                (!maximum && profile.gold < profile.PowerUpgradeCost ? " / Fight and retry to earn more." : ""),
                26, Muted, new Vector2(0.08f, 0.115f), new Vector2(0.92f, 0.17f));
            Fit((RectTransform)MakeButton("CloseTraining", modalCard, "Back to hero", CloseModal, false, 32).transform,
                new Vector2(0.20f, 0.025f), new Vector2(0.80f, 0.105f));
        }

        private void ShowSettings()
        {
            if (openingChest) return;
            ClearChildren(modalCard); modal.gameObject.SetActive(true);
#if UNITY_EDITOR
            // Keep the destructive editor shortcut away from regular play controls.
            var reset = MakeButton("DeveloperResetProgress", modalCard, "DEV reset", ResetForDevelopment, false, 24);
            Fit((RectTransform)reset.transform, new Vector2(0.015f, 0.895f), new Vector2(0.235f, 0.97f));
#endif
            GameUi.Settings(modalCard, CloseModal, () => ShowInformation("How to play", GameUi.HelpText),
                () => ShowInformation("About & privacy", GameUi.AboutText));
        }

        public bool UpgradeGold()
        {
            if (!profile.TryUpgradeGold()) return false;
            profile.Save();
            RefreshWallet();
            return true;
        }

        public void ShowGoldTraining()
        {
            if (openingChest || loading) return;
            ClearChildren(modalCard); modal.gameObject.SetActive(true);
            bool maximum = profile.goldRank >= HeroProfile.MaxGoldRank;
            GameUi.Label("GoldTrainingTitle", modalCard, "Gold training", 60, White,
                new Vector2(0.07f, 0.83f), new Vector2(0.93f, 0.96f), GameTextRole.Display);
            GameUi.Label("GoldTrainingBonus", modalCard, "GOLD EARNED\n+" + profile.GoldBonusPercent + "%" +
                (maximum ? "\nMaximum rank" : "  >  +" + (profile.GoldBonusPercent + HeroProfile.GoldUpgradePercent) + "%\n+10% per rank"),
                42, Gold, new Vector2(0.08f, 0.57f), new Vector2(0.92f, 0.80f), GameTextRole.Number);
            GameUi.Label("GoldTrainingExplanation", modalCard,
                "Earn more gold from every enemy kill and first level clear.\n\nThe bonus is permanent and applies to new rewards immediately.",
                32, Muted, new Vector2(0.08f, 0.32f), new Vector2(0.92f, 0.56f));
            var upgrade = MakeButton("UpgradeGold", modalCard, maximum ? "Maximum rank" :
                "Train / " + GameUiTheme.Number(profile.GoldUpgradeCost) + " gold", () =>
                { if (UpgradeGold()) ShowGoldTraining(); }, true, 34);
            upgrade.interactable = !maximum && profile.gold >= profile.GoldUpgradeCost;
            Fit((RectTransform)upgrade.transform, new Vector2(0.10f, 0.18f), new Vector2(0.90f, 0.29f));
            GameUi.Label("GoldTrainingWallet", modalCard, "Your gold: " + GameUiTheme.Number(profile.gold),
                26, Muted, new Vector2(0.08f, 0.115f), new Vector2(0.92f, 0.17f));
            Fit((RectTransform)MakeButton("CloseGoldTraining", modalCard, "Back to hero", CloseModal, false, 32).transform,
                new Vector2(0.20f, 0.025f), new Vector2(0.80f, 0.105f));
        }

#if UNITY_EDITOR
        public void ResetForDevelopment()
        {
            if (openingChest || loading || !Application.isPlaying) return;
            GameSave.ResetForDevelopment(catalog);
            loading = true;
            SceneManager.LoadSceneAsync("HeroCenter");
        }
#endif

        private void ShowInformation(string heading, string copy)
        {
            ClearChildren(modalCard); modal.gameObject.SetActive(true);
            GameUi.Label("InformationTitle", modalCard, heading, 60, White, new Vector2(0.06f, 0.85f), new Vector2(0.94f, 0.97f), GameTextRole.Display);
            var info = GameUi.Label("InformationText", modalCard, copy, 34, Muted, new Vector2(0.09f, 0.20f), new Vector2(0.91f, 0.84f));
            info.enableAutoSizing = true; info.fontSizeMin = 22; info.fontSizeMax = 34;
            Fit((RectTransform)MakeButton("InformationBack", modalCard, "Back", ShowSettings, true).transform,
                new Vector2(0.16f, 0.055f), new Vector2(0.84f, 0.16f));
        }

        public void ShowJourney()
        {
            if (openingChest || loading) return;
            ClearChildren(modalCard); modal.gameObject.SetActive(true);
            GameUi.Label("JourneyTitle", modalCard, "Your journey", 62, White,
                new Vector2(0.06f, 0.905f), new Vector2(0.94f, 0.992f), GameTextRole.Display);
            GameUi.Label("JourneyProgress", modalCard, profile.completedStages.Count + " / 24 keeps    " +
                profile.TotalCrowns + " / 120 crowns", 32, GameUiTheme.CrownGold,
                new Vector2(0.06f, 0.853f), new Vector2(0.94f, 0.911f), GameTextRole.Action);
            for (int chapter = 0; chapter < 4; chapter++)
            {
                float bottom = 0.68f - chapter * 0.17f;
                int first = chapter * 6;
                var heading = Label("Region", modalCard, CampaignConfig.Chapter(first), 38,
                    GameUiTheme.ChapterColors[chapter], GameTextRole.Display, new Vector2(0.045f, bottom + 0.103f),
                    new Vector2(0.95f, bottom + 0.163f));
                heading.alignment = TextAlignmentOptions.MidlineLeft;
                for (int column = 0; column < 6; column++)
                {
                    int stage = first + column;
                    bool cleared = profile.completedStages.Contains(stage), unlocked = stage <= profile.HighestUnlockedStage;
                    float left = 0.036f + column * 0.156f;
                    var button = MakeButton("SelectStage_" + stage, modalCard, (stage + 1).ToString("00"), () =>
                    {
                        PlayerPrefs.SetInt(CampaignConfig.SelectedStageKey, stage);
                        StartAdventure();
                    }, unlocked && !cleared, 37);
                    button.interactable = unlocked;
                    Fit((RectTransform)button.transform, new Vector2(left, bottom), new Vector2(left + 0.147f, bottom + 0.102f));
                    if (cleared || !unlocked)
                        Fit(button.GetComponentInChildren<TMP_Text>().rectTransform, new Vector2(0, 0.39f), new Vector2(1, 0.92f));
                    if (!unlocked)
                    {
                        var padlock = Rect("Locked", button.transform, new Vector2(0.26f, 0.11f), new Vector2(0.74f, 0.42f)).gameObject.AddComponent<GameUiShape>();
                        padlock.Configure(GameUiShape.Shape.Lock, Muted);
                        padlock.raycastTarget = false;
                    }
                    if (cleared)
                    {
                        GameUiTheme.Crown(button.transform, new Vector2(0.29f, 0.28f), Vector2.zero, 30);
                        GameUi.Label("Best", button.transform, profile.bestCrowns[stage] + "/5", 24, GameUiTheme.CrownGold,
                            new Vector2(0.4f, 0.13f), new Vector2(0.89f, 0.44f), GameTextRole.Action);
                    }
                }
            }
            Fit((RectTransform)MakeButton("CloseJourney", modalCard, "Back to hero", CloseModal, false, 34).transform,
                new Vector2(0.16f, 0.025f), new Vector2(0.84f, 0.135f));
        }

        public void CloseModal()
        {
            if (openingChest) return;
            modal.gameObject.SetActive(false);
        }

        public void StartAdventure()
        {
            if (loading || openingChest || !Application.isPlaying) return;
            if (PlayerPrefs.GetInt("HeroWars.LearnedRules", 0) == 0)
            {
                ClearChildren(modalCard); modal.gameObject.SetActive(true);
                GameUi.Label("WelcomeTitle", modalCard, "Pick your battles", 64, White, new Vector2(0.06f, 0.83f), new Vector2(0.94f, 0.96f), GameTextRole.Display);
                var rules = GameUi.Label("WelcomeRules", modalCard, "Hold a guard to preview. Release to strike or slide left to cancel. Beat a lower number to absorb its power. A tie defeats you.\n\nTap Surge for 50% more power on one strike per tower. Try it on the crowned guard first.\n\nFollow each crown order. Clear all five towers to earn a gem for every crown above your best.", 35, Muted, new Vector2(0.09f, 0.24f), new Vector2(0.91f, 0.81f));
                rules.enableAutoSizing = true; rules.fontSizeMin = 24; rules.fontSizeMax = 35;
                Fit((RectTransform)MakeButton("BeginAdventure", modalCard, "Begin adventure", () =>
                { PlayerPrefs.SetInt("HeroWars.LearnedRules", 1); StartAdventure(); }, true, 36).transform,
                    new Vector2(0.10f, 0.08f), new Vector2(0.90f, 0.19f));
                return;
            }
            if (freshAttempt && !PlayerPrefs.HasKey(CampaignConfig.SelectedStageKey))
                PlayerPrefs.SetInt(CampaignConfig.SelectedStageKey, adventureStage);
            profile.Save(); loading = true;
            adventureText.text = "Entering keep...";
            SceneManager.LoadSceneAsync("TowerPrototype");
        }

        public static void ReturnToTraining()
        {
            openTraining = true;
            ReturnToHeroCenter();
        }

        public static void ReturnToHeroCenter()
        { SceneManager.LoadSceneAsync("HeroCenter"); }

        private void Notify(string message)
        {
            if (!Application.isPlaying) return;
            if (toastRoutine != null) StopCoroutine(toastRoutine);
            toast.GetComponentInChildren<TMP_Text>().text = message;
            toastRoutine = StartCoroutine(ShowToast());
        }
        private IEnumerator ShowToast()
        { toast.gameObject.SetActive(true); yield return new WaitForSecondsRealtime(3.5f); toast.gameObject.SetActive(false); toastRoutine = null; }

        private void Update()
        {
            if (safe == null) return;
            UpdateSafeArea();
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (modal.gameObject.activeSelf) CloseModal(); else ShowPage(0);
            }
        }

        private void LateUpdate()
        {
            // CanvasScaler and safe-area changes can resize an already open category.
            if (page == 1) UpdateInventoryLayout();
        }

        private void UpdateInventoryLayout()
        {
            if (inventoryGrid == null) return;
            float width = ((RectTransform)inventoryContent.parent).rect.width;
            float available = width - inventoryGrid.padding.horizontal - inventoryGrid.spacing.x * 2;
            Vector2 size = new Vector2(Mathf.Max(1, available / 3), 242);
            if (inventoryGrid.cellSize != size) inventoryGrid.cellSize = size;
        }

        private void UpdateSafeArea()
        {
            Vector2 screen = new Vector2(Mathf.Max(1, Screen.width), Mathf.Max(1, Screen.height));
            if (screen == lastScreen && Screen.safeArea == lastSafeArea) return;
            lastScreen = screen; lastSafeArea = Screen.safeArea;
            GameUi.ConfigureScaler(safe.GetComponentInParent<UnityEngine.UI.CanvasScaler>());
            Canvas.ForceUpdateCanvases();
            GameUi.FitPainting(gallery, screen);
            GameUi.FitSafeArea(safe);
            GameUi.FitSafeArea((RectTransform)modalCard.parent);
        }

        private UnityEngine.UI.Button MakeButton(string name, Transform parent, string text, UnityEngine.Events.UnityAction callback, bool primary, float fontSize = 30)
        {
            return GameUi.Button(name, parent, text, callback, primary, fontSize);
        }

        private static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false); Fit(rect, min, max); return rect;
        }
        private static RectTransform Panel(string name, Transform parent, Vector2 min, Vector2 max, Color color)
        {
            RectTransform rect = Rect(name, parent, min, max);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>(); image.color = color; image.raycastTarget = false;
            return rect;
        }
        private static UnityEngine.UI.Image Icon(string name, Transform parent, Sprite sprite, Vector2 min, Vector2 max)
        {
            var rect = Rect(name, parent, min, max);
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>(); image.sprite = sprite; image.preserveAspect = true; image.raycastTarget = false;
            if (sprite == null) image.color = Color.clear;
            return image;
        }
        private static TMP_Text Label(string name, Transform parent, string text, float size, Color color, GameTextRole role = GameTextRole.Body)
        {
            var label = Rect(name, parent, Vector2.zero, Vector2.one).gameObject.AddComponent<TextMeshProUGUI>();
            label.font = GameUiTheme.Font(role); label.text = text; label.fontSize = size; label.color = color;
            label.fontStyle = FontStyles.Normal; label.raycastTarget = false;
            label.textWrappingMode = TextWrappingModes.Normal; label.overflowMode = TextOverflowModes.Ellipsis;
            return label;
        }
        private static TMP_Text Label(string name, Transform parent, string text, float size, Color color, GameTextRole role, Vector2 min, Vector2 max)
        { TMP_Text label = Label(name, parent, text, size, color, role); Fit(label.rectTransform, min, max); return label; }
        private static void Fit(RectTransform rect, Vector2 min, Vector2 max)
        { rect.anchorMin = min; rect.anchorMax = max; rect.pivot = Vector2.one * 0.5f; rect.offsetMin = rect.offsetMax = Vector2.zero; }
        private static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        { rect.anchorMin = rect.anchorMax = anchor; rect.pivot = pivot; rect.sizeDelta = size; rect.anchoredPosition = position; }
        private static UnityEngine.UI.Image Frame(RectTransform parent, Color color)
        {
            RectTransform top = Panel("RarityEdge", parent, new Vector2(0, 1), Vector2.one, color);
            top.offsetMin = new Vector2(0, -3);
            Panel("BottomEdge", parent, Vector2.zero, new Vector2(1, 0), color * new Color(1, 1, 1, 0.35f)).offsetMax = new Vector2(0, 1);
            return top.GetComponent<UnityEngine.UI.Image>();
        }
        private static void ClearChildren(Transform root)
        {
            for (int i = root.childCount - 1; i >= 0; i--)
            {
                GameObject child = root.GetChild(i).gameObject; child.SetActive(false);
                if (Application.isPlaying) Destroy(child); else DestroyImmediate(child);
            }
        }
    }
}
