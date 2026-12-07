using System;
using System.Linq;
using System.Collections.Generic;
using Godot;
using AIOTweaks.Core;
using AIOTweaks.Core.Config;
using AIOTweaks.Core.Logging;
using AIOTweaks.Core.State;
using AIOTweaks.Cheats;
using AIOTweaks.Hooks;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;

namespace AIOTweaks.UI.Menu;

public partial class ModSettingsDialog : CanvasLayer
{
    private Control BuildPlayerTab()
    {
        var scroll = new ScrollContainer 
        { 
            Name = "Player Sandbox", 
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, 
            SizeFlagsVertical = Control.SizeFlags.ExpandFill 
        };
        var rootVbox = new VBoxContainer 
        { 
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, 
            SizeFlagsVertical = Control.SizeFlags.ExpandFill 
        };
        rootVbox.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(rootVbox);

        var selectedChar = GameHelper.GetSelectedCharacterModel();
        var activePlayer = GameHelper.GetActivePlayer();

        int defaultGold = activePlayer != null ? activePlayer.Gold : (selectedChar != null ? selectedChar.StartingGold : 99);
        int defaultMaxHp = (activePlayer?.Creature != null) ? (int)activePlayer.Creature.MaxHp : (selectedChar != null ? selectedChar.StartingHp : 80);
        int defaultCurrentHp = (activePlayer?.Creature != null) ? (int)activePlayer.Creature.CurrentHp : defaultMaxHp;

        var vitalsBox = new VBoxContainer();
        vitalsBox.AddThemeConstantOverride("separation", 10);

        var goldRow = new HBoxContainer();
        goldRow.AddThemeConstantOverride("separation", 8);
        goldRow.AddChild(new Label { Text = "Gold Amount: ", CustomMinimumSize = new Vector2(140, 0) });
        _goldAmountSpin = new SpinBox { MinValue = 0, MaxValue = 99999, Step = 50, Value = Math.Max(0, defaultGold), CustomMinimumSize = new Vector2(120, 0) }.MakeNumericOnly();
        var addGoldBtn = new Button { Text = " Add Gold ", CustomMinimumSize = new Vector2(110, 32) };
        addGoldBtn.Pressed += () => InventoryDirector.AddGold((int)_goldAmountSpin.Value);
        var setGoldBtn = new Button { Text = " Set Exact Gold ", CustomMinimumSize = new Vector2(130, 32) };
        setGoldBtn.Pressed += () => InventoryDirector.SetGold((int)_goldAmountSpin.Value);
        goldRow.AddChild(_goldAmountSpin);
        goldRow.AddChild(addGoldBtn);
        goldRow.AddChild(setGoldBtn);
        vitalsBox.AddChild(goldRow);

        var healRow = new HBoxContainer();
        healRow.AddThemeConstantOverride("separation", 8);
        healRow.AddChild(new Label { Text = "Heal Amount: ", CustomMinimumSize = new Vector2(140, 0) });
        _currentHpAmountSpin = new SpinBox { MinValue = 1, MaxValue = 999, Step = 10, Value = defaultCurrentHp, CustomMinimumSize = new Vector2(120, 0) }.MakeNumericOnly();
        var healBtn = new Button { Text = " Heal Player ", CustomMinimumSize = new Vector2(110, 32) };
        healBtn.Pressed += () => InventoryDirector.Heal((int)_currentHpAmountSpin.Value);
        healRow.AddChild(_currentHpAmountSpin);
        healRow.AddChild(healBtn);
        vitalsBox.AddChild(healRow);

        var damageRow = new HBoxContainer();
        damageRow.AddThemeConstantOverride("separation", 8);
        damageRow.AddChild(new Label { Text = "Damage Amount: ", CustomMinimumSize = new Vector2(140, 0) });
        _damageAmountSpin = new SpinBox { MinValue = 1, MaxValue = 999, Step = 5, Value = 5, CustomMinimumSize = new Vector2(120, 0) }.MakeNumericOnly();
        var damageBtn = new Button { Text = " Damage Player ", CustomMinimumSize = new Vector2(110, 32) };
        damageBtn.Pressed += () => InventoryDirector.DamagePlayer((int)_damageAmountSpin.Value);
        damageRow.AddChild(_damageAmountSpin);
        damageRow.AddChild(damageBtn);
        vitalsBox.AddChild(damageRow);

        var maxHpRow = new HBoxContainer();
        maxHpRow.AddThemeConstantOverride("separation", 8);
        maxHpRow.AddChild(new Label { Text = "Max HP Amount: ", CustomMinimumSize = new Vector2(140, 0) });
        _maxHpAmountSpin = new SpinBox { MinValue = 1, MaxValue = 999, Step = 10, Value = defaultMaxHp, CustomMinimumSize = new Vector2(120, 0) }.MakeNumericOnly();
        var maxHpBtn = new Button { Text = " Set Max HP ", CustomMinimumSize = new Vector2(110, 32) };
        maxHpBtn.Pressed += () => InventoryDirector.SetMaxHp((int)_maxHpAmountSpin.Value);
        maxHpRow.AddChild(_maxHpAmountSpin);
        maxHpRow.AddChild(maxHpBtn);
        vitalsBox.AddChild(maxHpRow);

        var potionSlotRow = new HBoxContainer();
        potionSlotRow.AddThemeConstantOverride("separation", 8);
        potionSlotRow.AddChild(new Label { Text = "Potion Slots: ", CustomMinimumSize = new Vector2(140, 0) });
        _playerPotionSlotSpin = new SpinBox { MinValue = 1, MaxValue = 10, Step = 1, Value = PotionDirector.GetMaxPotionSlots(), CustomMinimumSize = new Vector2(120, 0), TooltipText = "Real-time maximum potion slots." }.MakeNumericOnly();
        _playerPotionSlotSpin.ValueChanged += val =>
        {
            if (_isLoadingSettings) return;
            PotionDirector.SetMaxPotionSlots((int)val);
            RefreshRealTimePotionTabs();
        };
        var clearPotionsBtn = new Button { Text = " Discard All Potions ", CustomMinimumSize = new Vector2(160, 32) };
        clearPotionsBtn.Pressed += () => { PotionDirector.ClearAllPotions(); RefreshRealTimePotionTabs(); };
        potionSlotRow.AddChild(_playerPotionSlotSpin);
        potionSlotRow.AddChild(clearPotionsBtn);
        vitalsBox.AddChild(potionSlotRow);

        rootVbox.AddChild(CreateSectionCard("Gold & Health Manipulation", vitalsBox, new Color(0.4f, 0.95f, 0.65f)));

        var eventCardBox = new VBoxContainer();
        eventCardBox.AddThemeConstantOverride("separation", 10);

        var shopRow = new HBoxContainer();
        shopRow.AddThemeConstantOverride("separation", 10);
        var openShopBtn = new Button
        {
            Text = " Open Shop Anywhere (Randomized) ",
            CustomMinimumSize = new Vector2(260, 36),
            TooltipText = "Directly transitions and opens a freshly randomized merchant shop room anywhere during a run (cards, relics, potions, card removal)."
        };
        openShopBtn.Pressed += () =>
        {
            if (GameHelper.OpenShopMenu())
            {
                CloseDialog();
            }
        };
        shopRow.AddChild(openShopBtn);

        var openRestBtn = new Button
        {
            Text = " Open Rest Site ",
            CustomMinimumSize = new Vector2(150, 36),
            TooltipText = "Directly transitions into a Rest Site room during an active run."
        };
        openRestBtn.Pressed += () =>
        {
            if (InventoryDirector.OpenRestSite())
            {
                CloseDialog();
            }
        };
        shopRow.AddChild(openRestBtn);

        var openTreasureBtn = new Button
        {
            Text = " Open Treasure Room ",
            CustomMinimumSize = new Vector2(170, 36),
            TooltipText = "Directly transitions into a Treasure Room during an active run."
        };
        openTreasureBtn.Pressed += () =>
        {
            if (InventoryDirector.OpenTreasureRoom())
            {
                CloseDialog();
            }
        };
        shopRow.AddChild(openTreasureBtn);
        eventCardBox.AddChild(shopRow);
        
        var indicatorRow = new HBoxContainer();
        indicatorRow.AddThemeConstantOverride("separation", 8);
        indicatorRow.AddChild(new Label { Text = "Current Override: " });
        _eventOverrideLabel = new Label { Text = "None", Modulate = new Color(1f, 0.5f, 0.5f) };
        indicatorRow.AddChild(_eventOverrideLabel);
        
        var clearEventBtn = new Button { Text = " Clear Override " };
        clearEventBtn.Pressed += EventDirector.ClearForcedEvent;
        indicatorRow.AddChild(clearEventBtn);
        eventCardBox.AddChild(indicatorRow);

        EventDirector.OnForcedEventChanged += OnForcedEventChanged;

        var searchRow = new HBoxContainer();
        var searchInput = new LineEdit
        {
            PlaceholderText = "Search events by name, ID, or type...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        searchRow.AddChild(searchInput);
        eventCardBox.AddChild(searchRow);

        var eventScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 280),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        eventCardBox.AddChild(eventScroll);

        var grid = new GridContainer 
        { 
            Columns = 3, 
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        eventScroll.AddChild(grid);

        var allEvents = GameHelper.GetAllEventInfos();
        var eventEntries = new System.Collections.Generic.List<(GameHelper.EventInfo Info, Control Container)>();

        foreach (var info in allEvents)
        {
            string fullTooltip = GameHelper.GetEventFullTooltip(info);

            var panel = new FormattedTooltipPanel 
            { 
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                TooltipText = fullTooltip
            };
            var borderCol = info.IsAncient ? new Color(1f, 0.75f, 0.3f, 0.8f) : new Color(0.3f, 0.55f, 0.85f, 0.6f);
            var style = new StyleBoxFlat
            {
                BgColor = new Color(0.12f, 0.12f, 0.18f, 0.95f),
                BorderWidthBottom = 1,
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderColor = borderCol,
                CornerRadiusTopLeft = 6,
                CornerRadiusTopRight = 6,
                CornerRadiusBottomLeft = 6,
                CornerRadiusBottomRight = 6
            };
            panel.AddThemeStyleboxOverride("panel", style);

            var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            margin.AddThemeConstantOverride("margin_top", 8);
            margin.AddThemeConstantOverride("margin_bottom", 8);
            margin.AddThemeConstantOverride("margin_left", 10);
            margin.AddThemeConstantOverride("margin_right", 10);
            panel.AddChild(margin);

            var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = Control.MouseFilterEnum.Pass };
            margin.AddChild(row);

            var infoVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
            
            var badgeRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            var badge = new Label
            {
                Text = info.IsAncient ? "[Ancient Event]" : "[Standard Event]",
                Modulate = info.IsAncient ? new Color(1f, 0.8f, 0.35f) : new Color(0.4f, 0.85f, 1f),
                MouseFilter = Control.MouseFilterEnum.Pass
            };
            badgeRow.AddChild(badge);
            infoVBox.AddChild(badgeRow);

            var titleLbl = new FormattedTooltipLabel
            {
                Text = info.DisplayName,
                CustomMinimumSize = new Vector2(160, 0),
                ClipText = true,
                Modulate = info.IsAncient ? new Color(1f, 0.95f, 0.7f) : new Color(1f, 1f, 1f),
                TooltipText = fullTooltip
            };
            infoVBox.AddChild(titleLbl);

            var idLbl = new Label
            {
                Text = $"Type: {info.TypeName}",
                Modulate = new Color(0.6f, 0.65f, 0.75f, 0.7f),
                MouseFilter = Control.MouseFilterEnum.Pass
            };
            infoVBox.AddChild(idLbl);
            row.AddChild(infoVBox);

            var btnCol = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            btnCol.AddThemeConstantOverride("separation", 4);

            var forceBtn = new Button 
            { 
                Text = " Force ", 
                TooltipText = $"Force immediate travel/trigger for {info.DisplayName}",
                CustomMinimumSize = new Vector2(64, 28)
            };
            forceBtn.Pressed += () => EventDirector.ForceImmediateEvent(info.Id);
            btnCol.AddChild(forceBtn);

            var queueBtn = new Button
            {
                Text = " Queue ",
                TooltipText = $"Queue {info.DisplayName} as the next encountered event",
                CustomMinimumSize = new Vector2(64, 28)
            };
            queueBtn.Pressed += () => EventDirector.ForceNextEvent(info.Id);
            btnCol.AddChild(queueBtn);

            row.AddChild(btnCol);

            grid.AddChild(panel);
            eventEntries.Add((info, panel));
        }

        searchInput.TextChanged += query =>
        {
            string q = query.Trim();
            foreach (var (info, container) in eventEntries)
            {
                bool matches = string.IsNullOrEmpty(q) || 
                               info.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                               info.Id.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                               info.TypeName.Contains(q, StringComparison.OrdinalIgnoreCase);
                container.Visible = matches;
            }
        };

        string? currentForced = EventDirector.GetForcedEvent();
        if (!string.IsNullOrEmpty(currentForced))
        {
            var curInfo = allEvents.FirstOrDefault(e => e.Id.Equals(currentForced, StringComparison.OrdinalIgnoreCase));
            _eventOverrideLabel.Text = curInfo != null ? $"{curInfo.DisplayName} [{curInfo.Id}]" : currentForced;
        }
        else
        {
            _eventOverrideLabel.Text = "None";
        }

        rootVbox.AddChild(CreateSectionCard("Special Rooms & Event Director", eventCardBox, new Color(1f, 0.88f, 0.4f)));

        rootVbox.AddChild(CreateSectionCard("Encounter & Boss Spawner", BuildEncounterSpawnerSection(), new Color(1f, 0.5f, 0.4f)));

        return scroll;
    }

    private Control BuildEncounterSpawnerSection()
    {
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);

        var filterRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        filterRow.AddThemeConstantOverride("separation", 8);

        var searchInput = new LineEdit
        {
            PlaceholderText = "Search encounters & bosses by name or ID...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        filterRow.AddChild(searchInput);

        var roomTypeOption = new OptionButton { CustomMinimumSize = new Vector2(150, 0) };
        roomTypeOption.AddItem("All Types", 0);
        roomTypeOption.SetItemMetadata(0, "");

        var allEncounters = GameHelper.GetAllEncounterInfos();
        var distinctTypes = allEncounters
            .Select(e => e.RoomType)
            .Distinct()
            .OrderBy(t => t == MegaCrit.Sts2.Core.Rooms.RoomType.Monster ? 0 :
                         t == MegaCrit.Sts2.Core.Rooms.RoomType.Elite ? 1 :
                         t == MegaCrit.Sts2.Core.Rooms.RoomType.Boss ? 2 : 3)
            .ThenBy(t => t.ToString())
            .ToList();

        for (int i = 0; i < distinctTypes.Count; i++)
        {
            var rt = distinctTypes[i];
            roomTypeOption.AddItem(rt.ToString(), i + 1);
            roomTypeOption.SetItemMetadata(i + 1, rt.ToString());
        }
        filterRow.AddChild(roomTypeOption);
        box.AddChild(filterRow);

        var encounterScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 280),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        box.AddChild(encounterScroll);

        var grid = new GridContainer
        {
            Columns = 3,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 10);
        grid.AddThemeConstantOverride("v_separation", 10);
        encounterScroll.AddChild(grid);

        var encounterEntries = new List<(GameHelper.EncounterInfo Info, Control Container)>();

        foreach (var info in allEncounters)
        {
            bool isBoss = info.RoomType == MegaCrit.Sts2.Core.Rooms.RoomType.Boss;
            bool isElite = info.RoomType == MegaCrit.Sts2.Core.Rooms.RoomType.Elite;

            Color accent = isBoss
                ? new Color(1f, 0.45f, 0.35f)
                : isElite
                    ? new Color(0.85f, 0.55f, 1f)
                    : new Color(0.45f, 0.85f, 1f);

            var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var style = new StyleBoxFlat
            {
                BgColor = new Color(0.12f, 0.12f, 0.18f, 0.95f),
                BorderWidthBottom = 1,
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderColor = accent * 0.7f,
                CornerRadiusTopLeft = 6,
                CornerRadiusTopRight = 6,
                CornerRadiusBottomLeft = 6,
                CornerRadiusBottomRight = 6
            };
            panel.AddThemeStyleboxOverride("panel", style);

            var margin = new MarginContainer { MouseFilter = Control.MouseFilterEnum.Pass };
            margin.AddThemeConstantOverride("margin_top", 8);
            margin.AddThemeConstantOverride("margin_bottom", 8);
            margin.AddThemeConstantOverride("margin_left", 10);
            margin.AddThemeConstantOverride("margin_right", 10);
            panel.AddChild(margin);

            var row = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center };
            margin.AddChild(row);

            var infoVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            string weakSuffix = info.IsWeak ? " (Weak)" : "";
            infoVBox.AddChild(new Label
            {
                Text = $"[{info.RoomType}{weakSuffix}]",
                Modulate = accent
            });

            infoVBox.AddChild(new Label
            {
                Text = info.DisplayName,
                CustomMinimumSize = new Vector2(150, 0),
                ClipText = true,
                TooltipText = $"{info.DisplayName} [{info.Id}]"
            });

            infoVBox.AddChild(new Label
            {
                Text = $"ID: {info.Id}",
                Modulate = new Color(0.6f, 0.65f, 0.75f, 0.75f),
                ClipText = true
            });
            row.AddChild(infoVBox);

            var btnCol = new VBoxContainer();
            btnCol.AddThemeConstantOverride("separation", 4);

            string capturedId = info.Id;
            var fightBtn = new Button
            {
                Text = " Fight Now ",
                TooltipText = $"Immediately enter combat encounter '{info.DisplayName}'",
                CustomMinimumSize = new Vector2(96, 28)
            };
            fightBtn.Pressed += () =>
            {
                if (InventoryDirector.StartEncounter(capturedId))
                {
                    CloseDialog();
                }
            };
            btnCol.AddChild(fightBtn);

            if (isBoss)
            {
                var setBossBtn = new Button
                {
                    Text = " Set Act Boss ",
                    TooltipText = $"Replace the current act's boss with '{info.DisplayName}'",
                    CustomMinimumSize = new Vector2(96, 28)
                };
                setBossBtn.Pressed += () => InventoryDirector.SetActBoss(capturedId);
                btnCol.AddChild(setBossBtn);
            }

            row.AddChild(btnCol);
            grid.AddChild(panel);
            encounterEntries.Add((info, panel));
        }

        void ApplyFilter()
        {
            string q = searchInput.Text.Trim();
            string selectedType = roomTypeOption.Selected >= 0
                ? roomTypeOption.GetItemMetadata(roomTypeOption.Selected).AsString()
                : "";

            foreach (var (info, container) in encounterEntries)
            {
                bool matchesQuery = string.IsNullOrEmpty(q) ||
                    info.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    info.Id.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    info.TypeName.Contains(q, StringComparison.OrdinalIgnoreCase);

                bool matchesType = string.IsNullOrEmpty(selectedType) ||
                    info.RoomType.ToString().Equals(selectedType, StringComparison.OrdinalIgnoreCase);

                container.Visible = matchesQuery && matchesType;
            }
        }

        searchInput.TextChanged += _ => ApplyFilter();
        roomTypeOption.ItemSelected += _ => ApplyFilter();

        return box;
    }

}
