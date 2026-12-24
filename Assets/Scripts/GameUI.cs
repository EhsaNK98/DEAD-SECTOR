using System;
using System.Collections.Generic;
using UnityEngine;

namespace DeadSector
{
    /// <summary>
    /// Immediate-mode mobile interface with a virtual stick and touch aiming.
    /// The layout scales from the actual screen size and uses only English text.
    /// </summary>
    public sealed class GameUI : MonoBehaviour
    {
        public GameRuntime runtime;
        public Vector2 MoveInput { get; private set; }
        public bool FireHeld { get; private set; }
        public bool IsAiming { get; private set; }

        private int movementTouchId = -1;
        private int aimTouchId = -1;
        private int fireTouchId = -1;
        private Vector2 movementOrigin;
        private Vector2 aimScreenPosition;
        private bool inventoryOpen;
        private string selectedItem;
        private string notification = string.Empty;
        private float notificationTime;
        private float damageFlash;
        private GUIStyle titleStyle;
        private GUIStyle headingStyle;
        private GUIStyle labelStyle;
        private GUIStyle smallStyle;
        private GUIStyle buttonStyle;
        private GUIStyle dangerButtonStyle;
        private GUIStyle panelStyle;
        private GUIStyle itemStyle;

        public void Initialize(GameRuntime owner)
        {
            runtime = owner;
        }

        private void Update()
        {
            if (notificationTime > 0f)
                notificationTime -= Time.deltaTime;
            if (damageFlash > 0f)
                damageFlash -= Time.deltaTime * 2.5f;
            if (runtime == null || runtime.Mode != GameMode.Raid)
            {
                MoveInput = Vector2.zero;
                FireHeld = false;
                IsAiming = false;
                return;
            }
            HandleTouchInput();
        }

        private void HandleTouchInput()
        {
            MoveInput = Vector2.zero;
            FireHeld = false;
            IsAiming = false;
            float scale = UiScale;
            Vector2 fireCenter = new Vector2(Screen.width - 105f * scale, Screen.height - 115f * scale);
            float fireRadius = 72f * scale;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                Vector2 guiPosition = GuiPosition(touch.position);
                if (touch.phase == TouchPhase.Began)
                {
                    if (Vector2.Distance(guiPosition, fireCenter) <= fireRadius && fireTouchId < 0)
                    {
                        fireTouchId = touch.fingerId;
                    }
                    else if (guiPosition.x < Screen.width * 0.46f && guiPosition.y > Screen.height * 0.52f && movementTouchId < 0)
                    {
                        movementTouchId = touch.fingerId;
                        movementOrigin = guiPosition;
                    }
                    else if (guiPosition.x > Screen.width * 0.46f && aimTouchId < 0)
                    {
                        aimTouchId = touch.fingerId;
                        aimScreenPosition = touch.position;
                        IsAiming = true;
                    }
                }
                if (touch.fingerId == movementTouchId)
                {
                    Vector2 delta = guiPosition - movementOrigin;
                    MoveInput = Vector2.ClampMagnitude(delta / (62f * scale), 1f);
                    if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    {
                        movementTouchId = -1;
                        MoveInput = Vector2.zero;
                    }
                }
                if (touch.fingerId == aimTouchId)
                {
                    aimScreenPosition = touch.position;
                    IsAiming = touch.phase != TouchPhase.Ended && touch.phase != TouchPhase.Canceled;
                    if (!IsAiming)
                        aimTouchId = -1;
                }
                if (touch.fingerId == fireTouchId)
                {
                    FireHeld = touch.phase != TouchPhase.Ended && touch.phase != TouchPhase.Canceled;
                    if (!FireHeld)
                        fireTouchId = -1;
                }
            }
            // Keep the states stable between touch events.
            if (fireTouchId >= 0)
                FireHeld = true;
            if (aimTouchId >= 0)
                IsAiming = true;
        }

        public Vector3 GetAimDirection(Vector3 origin)
        {
            if (!IsAiming || Camera.main == null)
                return Vector3.zero;
            Ray ray = Camera.main.ScreenPointToRay(aimScreenPosition);
            Plane ground = new Plane(Vector3.up, Vector3.zero);
            float distance;
            Vector3 point;
            if (!ground.Raycast(ray, out distance))
                return Vector3.zero;
            point = ray.GetPoint(distance);
            Vector3 direction = point - origin;
            direction.y = 0f;
            return direction.sqrMagnitude > 0.01f ? direction.normalized : Vector3.zero;
        }

        public void ToggleInventory()
        {
            if (runtime == null || (runtime.Mode != GameMode.Raid && runtime.Mode != GameMode.Paused))
                return;
            inventoryOpen = !inventoryOpen;
            if (inventoryOpen && runtime.Profile.activeRaid != null && runtime.Profile.activeRaid.carried.entries.Count > 0 && selectedItem == null)
                selectedItem = runtime.Profile.activeRaid.carried.entries[0].itemId;
        }

        public void CloseInventory()
        {
            inventoryOpen = false;
        }

        public void ShowNotification(string message)
        {
            notification = message ?? string.Empty;
            notificationTime = 4f;
        }

        public void DamageFlash()
        {
            damageFlash = 1f;
        }

        private float UiScale
        {
            get { return Mathf.Clamp(Screen.width / 1080f, 0.60f, 1.50f); }
        }

        private float DesignWidth { get { return Screen.width / UiScale; } }
        private float DesignHeight { get { return Screen.height / UiScale; } }

        private Rect R(float x, float y, float width, float height)
        {
            float scale = UiScale;
            return new Rect(x * scale, y * scale, width * scale, height * scale);
        }

        private static Vector2 GuiPosition(Vector2 screenPosition)
        {
            return new Vector2(screenPosition.x, Screen.height - screenPosition.y);
        }

        private void OnGUI()
        {
            if (runtime == null || runtime.Profile == null)
                return;
            EnsureStyles();
            float scale = UiScale;
            float width = DesignWidth;
            float height = DesignHeight;
            if (damageFlash > 0f)
            {
                Color oldColor = GUI.color;
                GUI.color = new Color(1f, 0.05f, 0.02f, damageFlash * 0.28f);
                GUI.Box(new Rect(0f, 0f, Screen.width, Screen.height), GUIContent.none, panelStyle);
                GUI.color = oldColor;
            }

            switch (runtime.Mode)
            {
                case GameMode.MainMenu:
                    DrawMainMenu(width, height);
                    break;
                case GameMode.Hideout:
                    DrawHideout(width, height);
                    break;
                case GameMode.Settings:
                    DrawSettings(width, height);
                    break;
                case GameMode.Raid:
                case GameMode.Paused:
                    DrawRaid(width, height);
                    if (runtime.Mode == GameMode.Paused)
                        DrawPause(width, height);
                    break;
                case GameMode.Dead:
                case GameMode.Extracted:
                    DrawResult(width, height);
                    break;
            }
            if (inventoryOpen && (runtime.Mode == GameMode.Raid || runtime.Mode == GameMode.Paused))
                DrawInventory(width, height);
            DrawNotification(width);
            GUI.color = Color.white;
        }

        private void EnsureStyles()
        {
            if (titleStyle != null)
                return;
            titleStyle = MakeStyle(GUI.skin.label, 52, TextAnchor.MiddleCenter, new Color(0.88f, 0.95f, 0.89f));
            titleStyle.fontStyle = FontStyle.Bold;
            headingStyle = MakeStyle(GUI.skin.label, 28, TextAnchor.MiddleLeft, new Color(0.75f, 0.88f, 0.80f));
            headingStyle.fontStyle = FontStyle.Bold;
            labelStyle = MakeStyle(GUI.skin.label, 20, TextAnchor.MiddleLeft, new Color(0.82f, 0.86f, 0.82f));
            smallStyle = MakeStyle(GUI.skin.label, 16, TextAnchor.MiddleLeft, new Color(0.62f, 0.72f, 0.67f));
            buttonStyle = MakeStyle(GUI.skin.button, 20, TextAnchor.MiddleCenter, new Color(0.88f, 0.96f, 0.90f));
            dangerButtonStyle = MakeStyle(GUI.skin.button, 20, TextAnchor.MiddleCenter, new Color(1.0f, 0.72f, 0.48f));
            panelStyle = MakeStyle(GUI.skin.box, 18, TextAnchor.MiddleLeft, Color.white);
            panelStyle.normal.background = Texture2D.whiteTexture;
            itemStyle = MakeStyle(GUI.skin.button, 14, TextAnchor.MiddleCenter, new Color(0.88f, 0.92f, 0.85f));
            itemStyle.normal.background = Texture2D.whiteTexture;
        }

        private GUIStyle MakeStyle(GUIStyle source, int size, TextAnchor anchor, Color color)
        {
            GUIStyle style = new GUIStyle(source);
            style.fontSize = Mathf.RoundToInt(size * UiScale);
            style.alignment = anchor;
            style.normal.textColor = color;
            style.hover.textColor = Color.white;
            style.active.textColor = Color.white;
            style.focused.textColor = color;
            return style;
        }

        private void Panel(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.Box(rect, GUIContent.none, panelStyle);
            GUI.color = old;
        }

        private void Button(string text, Rect rect, Action action, bool danger = false)
        {
            if (GUI.Button(rect, text, danger ? dangerButtonStyle : buttonStyle))
            {
                if (runtime.Audio != null)
                    runtime.Audio.PlayUi();
                action();
            }
        }

        private void Bar(Rect rect, float value, Color color)
        {
            Panel(rect, new Color(0.05f, 0.07f, 0.07f, 0.9f));
            Rect fill = new Rect(rect.x + 2f, rect.y + 2f, Mathf.Max(0f, (rect.width - 4f) * Mathf.Clamp01(value)), rect.height - 4f);
            Panel(fill, color);
        }

        private void DrawMainMenu(float width, float height)
        {
            Panel(R(0f, 0f, width, height), new Color(0.025f, 0.045f, 0.045f, 0.94f));
            Panel(R(54f, 54f, width - 108f, 4f), new Color(0.18f, 0.75f, 0.51f, 1f));
            GUI.Label(R(54f, 100f, width - 108f, 100f), "DEAD-SECTOR", titleStyle);
            GUI.Label(R(58f, 200f, width - 116f, 40f), "OFFLINE ISOMETRIC EXTRACTION SURVIVAL", headingStyle);
            GUI.Label(R(58f, 246f, width - 116f, 70f), "Prepare. Enter the sector. Recover what matters. Extract alive.", labelStyle);
            float buttonWidth = Mathf.Min(390f, width - 120f);
            float x = (width - buttonWidth) * 0.5f;
            string raidLabel = runtime.Profile.activeRaid != null ? "RESUME RAID" : "START RAID";
            Button(raidLabel, R(x, 330f, buttonWidth, 64f), runtime.StartRaid);
            Button("HIDEOUT AND CRAFTING", R(x, 410f, buttonWidth, 58f), runtime.ShowHideout);
            Button("GRAPHICS AND AUDIO SETTINGS", R(x, 484f, buttonWidth, 58f), runtime.OpenSettings);
            Button("SAVE PROFILE", R(x, 558f, buttonWidth, 58f), delegate { runtime.Save(); ShowNotification("Local profile saved."); });
            Button("QUIT GAME", R(x, 632f, buttonWidth, 58f), runtime.QuitGame, true);
            GUI.Label(R(58f, height - 100f, width - 116f, 30f), "OFFLINE | SINGLE PLAYER | ORIGINAL PROJECT ASSETS", smallStyle);
            GUI.Label(R(58f, height - 68f, width - 116f, 30f), "Vertical slice 0.1 | Unity 6 | Android", smallStyle);
        }

        private void DrawHideout(float width, float height)
        {
            Panel(R(0f, 0f, width, height), new Color(0.035f, 0.055f, 0.052f, 0.96f));
            GUI.Label(R(48f, 34f, width - 96f, 58f), "HIDEOUT / PREPARATION", titleStyle);
            GUI.Label(R(50f, 96f, width - 100f, 34f), "Secure stash value: " + runtime.GetStashValue() + "  |  Raids: " + runtime.Profile.raidsStarted + "  |  Extractions: " + runtime.Profile.successfulExtractions, labelStyle);
            float left = 50f;
            float top = 150f;
            float buttonWidth = (width - 120f) * 0.5f;
            string raidLabel = runtime.Profile.activeRaid != null ? "RESUME ACTIVE RAID" : "ENTER THE SECTOR";
            Button(raidLabel, R(left, top, buttonWidth, 58f), runtime.StartRaid);
            Button("CRAFT FIELD BANDAGE", R(left + buttonWidth + 20f, top, buttonWidth, 58f), delegate { runtime.Craft("bandage"); });
            Button("CRAFT TRAUMA KIT", R(left, top + 72f, buttonWidth, 58f), delegate { runtime.Craft("medkit"); });
            Button("CRAFT 9MM ROUNDS", R(left + buttonWidth + 20f, top + 72f, buttonWidth, 58f), delegate { runtime.Craft("pistol_ammo"); });
            Button("CRAFT ARMOR PLATE", R(left, top + 144f, buttonWidth, 58f), delegate { runtime.Craft("armor_plate"); });
            string unlockLabel = GetUnlockLabel();
            Button(unlockLabel, R(left + buttonWidth + 20f, top + 144f, buttonWidth, 58f), delegate { runtime.UnlockWeapon(GetNextLockedWeapon()); });
            GUI.Label(R(left, top + 224f, width - 100f, 32f), "Resources: cloth " + runtime.Profile.stash.Count("cloth") + " | scrap " + runtime.Profile.stash.Count("scrap") + " | electronics " + runtime.Profile.stash.Count("electronics") + " | fuel " + runtime.Profile.stash.Count("fuel"), smallStyle);
            GUI.Label(R(left, top + 264f, width - 100f, 32f), "Stash grid: " + runtime.Profile.stash.width + " x " + runtime.Profile.stash.height + " | Overflow: " + runtime.Profile.overflow.entries.Count + " stacks", smallStyle);
            DrawInventoryGrid(runtime.Profile.stash, R(left, top + 312f, 330f, 330f), false);
            float rightX = left + 370f;
            GUI.Label(R(rightX, top + 312f, width - rightX - 50f, 34f), "STASH MANIFEST", headingStyle);
            DrawItemManifest(runtime.Profile.stash, R(rightX, top + 354f, width - rightX - 50f, 250f));
            Button("SAVE PROFILE", R(rightX, top + 624f, 160f, 50f), delegate { runtime.Save(); ShowNotification("Local profile saved."); });
            Button("SETTINGS", R(rightX + 176f, top + 624f, 160f, 50f), runtime.OpenSettings);
            Button("MAIN MENU", R(left, height - 82f, 220f, 50f), runtime.ShowMainMenu);
            Button("BACK", R(width - 150f, height - 82f, 100f, 50f), runtime.ShowMainMenu);
        }

        private string GetNextLockedWeapon()
        {
            foreach (WeaponDefinition weapon in GameContent.GetWeapons())
                if (!runtime.GetUnlockedWeaponIds().Contains(weapon.id))
                    return weapon.id;
            return string.Empty;
        }

        private string GetUnlockLabel()
        {
            string id = GetNextLockedWeapon();
            if (string.IsNullOrEmpty(id))
                return "ALL WEAPONS UNLOCKED";
            WeaponDefinition weapon = GameContent.GetWeapon(id);
            return "UNLOCK " + weapon.displayName.ToUpperInvariant();
        }

        private void DrawSettings(float width, float height)
        {
            Panel(R(0f, 0f, width, height), new Color(0.035f, 0.055f, 0.052f, 0.97f));
            GUI.Label(R(50f, 40f, width - 100f, 60f), "SETTINGS", titleStyle);
            GUI.Label(R(52f, 110f, width - 104f, 30f), "Graphics presets are starting points. Measure performance on your device.", labelStyle);
            float x = 52f;
            float y = 170f;
            float buttonWidth = (width - 124f) / 5f;
            for (int i = 0; i < GraphicsController.PresetNames.Length; i++)
            {
                int preset = i;
                Button(GraphicsController.PresetNames[i], R(x + i * (buttonWidth + 10f), y, buttonWidth, 50f), delegate { runtime.ApplyGraphicsPreset(preset); });
            }
            GraphicsSettingsData settings = runtime.Profile.graphics;
            float sliderY = 260f;
            GUI.Label(R(x, sliderY, 300f, 30f), "Resolution scale: " + Mathf.RoundToInt(settings.resolutionScale * 100f) + "%", labelStyle);
            settings.resolutionScale = GUI.HorizontalSlider(R(x + 310f, sliderY + 4f, width - 430f, 24f), settings.resolutionScale, 0.5f, 1f);
            GUI.Label(R(x, sliderY + 62f, 300f, 30f), "Master volume: " + Mathf.RoundToInt(settings.masterVolume * 100f) + "%", labelStyle);
            settings.masterVolume = GUI.HorizontalSlider(R(x + 310f, sliderY + 66f, width - 430f, 24f), settings.masterVolume, 0f, 1f);
            GUI.Label(R(x, sliderY + 124f, 300f, 30f), "Music volume: " + Mathf.RoundToInt(settings.musicVolume * 100f) + "%", labelStyle);
            settings.musicVolume = GUI.HorizontalSlider(R(x + 310f, sliderY + 128f, width - 430f, 24f), settings.musicVolume, 0f, 1f);
            GUI.Label(R(x, sliderY + 186f, 300f, 30f), "Effects volume: " + Mathf.RoundToInt(settings.effectsVolume * 100f) + "%", labelStyle);
            settings.effectsVolume = GUI.HorizontalSlider(R(x + 310f, sliderY + 190f, width - 430f, 24f), settings.effectsVolume, 0f, 1f);
            GUI.Label(R(x, sliderY + 248f, 300f, 30f), "Frame rate limit: " + settings.frameRateLimit + " FPS", labelStyle);
            settings.frameRateLimit = Mathf.RoundToInt(GUI.HorizontalSlider(R(x + 310f, sliderY + 252f, width - 430f, 24f), settings.frameRateLimit, 30f, 120f));
            Button("APPLY SETTINGS", R(x, sliderY + 320f, 250f, 56f), runtime.ApplySettings);
            Button("BACK", R(width - 202f, sliderY + 320f, 150f, 56f), runtime.CloseSettings);
            GUI.Label(R(x, height - 100f, width - 100f, 50f), "Target: stable 60 FPS. Higher presets and frame rates require device testing.", smallStyle);
        }

        private void DrawRaid(float width, float height)
        {
            if (runtime.Player == null || runtime.Profile.activeRaid == null)
                return;
            PlayerController player = runtime.Player;
            Panel(R(24f, 22f, 330f, 116f), new Color(0.025f, 0.045f, 0.04f, 0.88f));
            GUI.Label(R(38f, 30f, 150f, 28f), "HEALTH " + Mathf.CeilToInt(player.Health), smallStyle);
            Bar(R(38f, 62f, 290f, 18f), player.Health / 100f, new Color(0.85f, 0.25f, 0.18f));
            GUI.Label(R(38f, 88f, 150f, 24f), "STAMINA", smallStyle);
            Bar(R(148f, 91f, 180f, 14f), player.Stamina / 100f, new Color(0.25f, 0.72f, 0.55f));

            Panel(R(width * 0.5f - 120f, 22f, 240f, 68f), new Color(0.025f, 0.045f, 0.04f, 0.88f));
            GUI.Label(R(width * 0.5f - 110f, 30f, 220f, 30f), FormatTime(runtime.RaidTime), headingStyle);
            GUI.Label(R(width * 0.5f - 110f, 62f, 220f, 22f), "RAID CLOCK", smallStyle);

            Panel(R(width - 300f, 22f, 276f, 116f), new Color(0.025f, 0.045f, 0.04f, 0.88f));
            GUI.Label(R(width - 286f, 30f, 250f, 28f), "LOOT VALUE " + runtime.GetRaidValue(), smallStyle);
            GUI.Label(R(width - 286f, 62f, 250f, 28f), "NOISE " + Mathf.RoundToInt(runtime.NoiseLevel * 100f) + "%", smallStyle);
            GUI.Label(R(width - 286f, 94f, 250f, 28f), "KILLS " + runtime.Profile.activeRaid.kills, smallStyle);

            string weaponText = player.CurrentWeapon != null ? player.CurrentWeapon.displayName : "Unarmed";
            string ammoText = player.CurrentWeapon != null && player.CurrentWeapon.category != "Melee" ? player.Magazine + " / " + runtime.GetAmmo(player.CurrentWeapon.ammoType) : "MELEE";
            Panel(R(24f, height - 190f, 360f, 74f), new Color(0.025f, 0.045f, 0.04f, 0.88f));
            GUI.Label(R(38f, height - 182f, 330f, 30f), weaponText, headingStyle);
            GUI.Label(R(38f, height - 148f, 330f, 26f), ammoText + (player.IsReloading ? " | RELOADING " + Mathf.RoundToInt(player.ReloadProgress * 100f) + "%" : string.Empty), labelStyle);

            DrawJoystick(width, height);
            Rect fireRect = R(width - 180f, height - 190f, 140f, 140f);
            Button("FIRE", fireRect, delegate { if (runtime.Player != null) runtime.Player.TryFire(); }, true);
            Button("RELOAD", R(width - 350f, height - 190f, 150f, 52f), runtime.Player.Reload);
            Button("SWITCH", R(width - 350f, height - 126f, 150f, 52f), delegate { runtime.Player.SwitchWeapon(1); });
            Button("INVENTORY", R(24f, height - 260f, 170f, 48f), ToggleInventory);
            string interactText = runtime.GetNearbyExtraction() != null ? "EXTRACT" : "SEARCH";
            Button(interactText, R(210f, height - 260f, 170f, 48f), runtime.Interact);
            Button("PAUSE", R(width - 154f, 154f, 130f, 50f), runtime.TogglePause);

            if (runtime.ExtractionActive)
            {
                Panel(R(width * 0.5f - 220f, 112f, 440f, 74f), new Color(0.04f, 0.16f, 0.12f, 0.94f));
                GUI.Label(R(width * 0.5f - 205f, 120f, 410f, 28f), "EXTRACTING: " + runtime.ActiveExtractionName, headingStyle);
                Bar(R(width * 0.5f - 200f, 156f, 400f, 16f), 1f - runtime.ExtractionRemaining / 8f, new Color(0.18f, 0.9f, 0.58f));
            }
        }

        private void DrawJoystick(float width, float height)
        {
            Vector2 center = new Vector2(112f, height - 112f);
            Panel(R(center.x - 72f, center.y - 72f, 144f, 144f), new Color(0.04f, 0.07f, 0.06f, 0.72f));
            Vector2 knob = center + MoveInput * 48f;
            Panel(R(knob.x - 30f, knob.y - 30f, 60f, 60f), new Color(0.25f, 0.72f, 0.55f, 0.85f));
            GUI.Label(R(center.x - 35f, center.y + 78f, 70f, 22f), "MOVE", smallStyle);
        }

        private void DrawPause(float width, float height)
        {
            Panel(R(0f, 0f, width, height), new Color(0.01f, 0.02f, 0.02f, 0.72f));
            float panelWidth = Mathf.Min(440f, width - 100f);
            float x = (width - panelWidth) * 0.5f;
            Panel(R(x, height * 0.5f - 230f, panelWidth, 460f), new Color(0.035f, 0.065f, 0.055f, 0.98f));
            GUI.Label(R(x + 20f, height * 0.5f - 200f, panelWidth - 40f, 54f), "PAUSED", titleStyle);
            Button("RESUME", R(x + 40f, height * 0.5f - 120f, panelWidth - 80f, 56f), runtime.TogglePause);
            Button("SAVE AND RETURN TO HIDEOUT", R(x + 40f, height * 0.5f - 50f, panelWidth - 80f, 56f), runtime.ReturnToHideout);
            Button("SETTINGS", R(x + 40f, height * 0.5f + 20f, panelWidth - 80f, 56f), runtime.OpenSettings);
            Button("MAIN MENU", R(x + 40f, height * 0.5f + 90f, panelWidth - 80f, 56f), runtime.ShowMainMenu);
        }

        private void DrawInventory(float width, float height)
        {
            Panel(R(0f, 0f, width, height), new Color(0.01f, 0.02f, 0.02f, 0.76f));
            float panelWidth = Mathf.Min(900f, width - 80f);
            float panelHeight = Mathf.Min(760f, height - 100f);
            float x = (width - panelWidth) * 0.5f;
            float y = (height - panelHeight) * 0.5f;
            Panel(R(x, y, panelWidth, panelHeight), new Color(0.035f, 0.065f, 0.055f, 0.99f));
            GUI.Label(R(x + 24f, y + 18f, panelWidth - 48f, 48f), "CARRIED INVENTORY", headingStyle);
            if (runtime.Profile.activeRaid == null)
                return;
            InventoryData inventory = runtime.Profile.activeRaid.carried;
            DrawInventoryGrid(inventory, R(x + 24f, y + 82f, 360f, 360f), true);
            float detailsX = x + 410f;
            GUI.Label(R(detailsX, y + 82f, panelWidth - 434f, 34f), "ITEM DETAILS", headingStyle);
            if (string.IsNullOrEmpty(selectedItem) && inventory.entries.Count > 0)
                selectedItem = inventory.entries[0].itemId;
            ItemDefinition definition = GameContent.GetItem(selectedItem);
            if (definition != null)
            {
                GUI.Label(R(detailsX, y + 126f, panelWidth - 434f, 34f), definition.displayName, labelStyle);
                GUI.Label(R(detailsX, y + 166f, panelWidth - 434f, 100f), definition.description, smallStyle);
                GUI.Label(R(detailsX, y + 278f, panelWidth - 434f, 30f), "Carried: " + inventory.Count(definition.id) + " | Value: " + (definition.value * inventory.Count(definition.id)), smallStyle);
                if (definition.id == "bandage" || definition.id == "medkit")
                    Button("USE ITEM", R(detailsX, y + 326f, 180f, 52f), delegate { runtime.UseItem(definition.id); });
                if (inventory.Count(definition.id) > 1)
                    Button("SPLIT ONE", R(detailsX + 196f, y + 326f, 180f, 52f), delegate { runtime.SplitItem(definition.id, 1); });
            }
            Button("SORT GRID", R(detailsX, y + 402f, 180f, 52f), runtime.SortRaidInventory);
            Button("CLOSE", R(x + panelWidth - 154f, y + panelHeight - 72f, 130f, 50f), CloseInventory);
            GUI.Label(R(x + 24f, y + panelHeight - 66f, 330f, 30f), "Tap an item to inspect it. Secure cache: " + runtime.Profile.activeRaid.secure.entries.Count + " stacks.", smallStyle);
        }

        private void DrawInventoryGrid(InventoryData inventory, Rect rect, bool interactive)
        {
            if (inventory == null)
                return;
            float cell = rect.width / Mathf.Max(1, inventory.width);
            for (int y = 0; y < inventory.height; y++)
            {
                for (int x = 0; x < inventory.width; x++)
                {
                    Rect cellRect = new Rect(rect.x + x * cell + 1f, rect.y + y * cell + 1f, cell - 2f, cell - 2f);
                    Panel(cellRect, new Color(0.10f, 0.15f, 0.13f, 0.85f));
                }
            }
            if (inventory.entries == null)
                return;
            foreach (InventoryEntry entry in inventory.entries)
            {
                if (entry == null)
                    continue;
                Rect itemRect = new Rect(rect.x + entry.x * cell + 3f, rect.y + entry.y * cell + 3f, entry.width * cell - 6f, entry.height * cell - 6f);
                string text = GameContent.GetItemName(entry.itemId) + "\n" + entry.count;
                if (interactive)
                {
                    if (GUI.Button(itemRect, text, itemStyle))
                        selectedItem = entry.itemId;
                }
                else
                {
                    Panel(itemRect, new Color(0.24f, 0.38f, 0.30f, 0.95f));
                    GUI.Label(itemRect, text, itemStyle);
                }
            }
        }

        private void DrawItemManifest(InventoryData inventory, Rect rect)
        {
            if (inventory == null || inventory.entries == null)
                return;
            float y = rect.y;
            int visible = 0;
            foreach (InventoryEntry entry in inventory.entries)
            {
                if (visible >= 8)
                    break;
                GUI.Label(new Rect(rect.x, y, rect.width, 28f), GameContent.GetItemName(entry.itemId) + " x" + entry.count, smallStyle);
                y += 30f;
                visible++;
            }
        }

        private void DrawResult(float width, float height)
        {
            Panel(R(0f, 0f, width, height), new Color(0.025f, 0.04f, 0.038f, 0.96f));
            bool extracted = runtime.Mode == GameMode.Extracted;
            GUI.Label(R(50f, 130f, width - 100f, 80f), extracted ? "EXTRACTION SUCCESSFUL" : "RAID LOST", titleStyle);
            Panel(R(width * 0.5f - 280f, 260f, 560f, 300f), new Color(0.04f, 0.07f, 0.06f, 0.98f));
            GUI.Label(R(width * 0.5f - 250f, 290f, 500f, 180f), runtime.LastResult, labelStyle);
            GUI.Label(R(width * 0.5f - 250f, 480f, 500f, 30f), "Total kills: " + runtime.Profile.kills + " | Successful extractions: " + runtime.Profile.successfulExtractions, smallStyle);
            Button("RETURN TO HIDEOUT", R(width * 0.5f - 220f, 620f, 440f, 62f), runtime.ReturnToHideout);
            Button("MAIN MENU", R(width * 0.5f - 220f, 700f, 440f, 54f), runtime.ShowMainMenu);
        }

        private void DrawNotification(float width)
        {
            if (notificationTime <= 0f || string.IsNullOrEmpty(notification))
                return;
            float notificationWidth = Mathf.Min(760f, width - 80f);
            Panel(R((width - notificationWidth) * 0.5f, 210f, notificationWidth, 58f), new Color(0.08f, 0.18f, 0.13f, 0.96f));
            GUI.Label(R((width - notificationWidth) * 0.5f + 16f, 216f, notificationWidth - 32f, 46f), notification, smallStyle);
        }

        private static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            return (total / 60).ToString("00") + ":" + (total % 60).ToString("00");
        }
    }
}
