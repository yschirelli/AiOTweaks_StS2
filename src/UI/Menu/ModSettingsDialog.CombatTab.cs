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
    private SpinBox? _enemyHpBlockAmountSpin;
    private OptionButton? _orbSelectOption;

    private Control BuildCombatSandboxTab()
    {
        var combatRoot = new VBoxContainer { Name = "Combat Sandbox", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };

        var subTabs = new TabContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        combatRoot.AddChild(subTabs);

        subTabs.AddChild(BuildCombatCheatsSubTab());
        subTabs.AddChild(BuildPlayerStatusSubTab());
        subTabs.AddChild(BuildEnemyStatusSubTab());

        AttachTabAnimations(subTabs, new Color(1f, 0.5f, 0.4f, 0.95f));

        subTabs.TabChanged += (subTabIdx) => RefreshRealTimeStatusTabs();

        return combatRoot;
    }

    private Control BuildCombatCheatsSubTab()
    {
        var scroll = new ScrollContainer 
        { 
            Name = "Cheats & Actions",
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

        var cheatsBox = new VBoxContainer();
        cheatsBox.AddThemeConstantOverride("separation", 10);

        var cheatsGrid = new GridContainer
        {
            Columns = 2,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        cheatsGrid.AddThemeConstantOverride("h_separation", 24);
        cheatsGrid.AddThemeConstantOverride("v_separation", 10);
        cheatsBox.AddChild(cheatsGrid);

        _godModeCheck = new CheckBox { Text = " God Mode (Immune to all incoming damage)" };
        _godModeCheck.Toggled += val => { if (_isLoadingSettings) return; RuntimeStateManager.GodModeEnabled = val; ConfigManager.SaveConfig(); };
        cheatsGrid.AddChild(_godModeCheck);

        _infEnergyCheck = new CheckBox { Text = " Infinite Energy (Playing cards does not drain energy)" };
        _infEnergyCheck.Toggled += val => { if (_isLoadingSettings) return; RuntimeStateManager.InfiniteEnergyEnabled = val; ConfigManager.SaveConfig(); };
        cheatsGrid.AddChild(_infEnergyCheck);

        _oneHitKillCheck = new CheckBox { Text = " 1-Hit Kill (Attacks deal lethal damage to enemies)" };
        _oneHitKillCheck.Toggled += val => { if (_isLoadingSettings) return; RuntimeStateManager.OneHitKillEnabled = val; ConfigManager.SaveConfig(); };
        cheatsGrid.AddChild(_oneHitKillCheck);

        _infPotionsCheck = new CheckBox { Text = " Infinite Potions (Using potions does not consume them)" };
        _infPotionsCheck.Toggled += val => { if (_isLoadingSettings) return; RuntimeStateManager.InfinitePotionsEnabled = val; ConfigManager.SaveConfig(); };
        cheatsGrid.AddChild(_infPotionsCheck);

        _noExhaustCheck = new CheckBox { Text = " No Card Exhaust (Exhausted cards are retained)" };
        _noExhaustCheck.Toggled += val => { if (_isLoadingSettings) return; RuntimeStateManager.NoCardExhaustEnabled = val; ConfigManager.SaveConfig(); };
        cheatsGrid.AddChild(_noExhaustCheck);

        _infStarsCheck = new CheckBox { Text = " Infinite Stars (Star-cost cards do not drain stars)" };
        _infStarsCheck.Toggled += val => { if (_isLoadingSettings) return; RuntimeStateManager.InfiniteStarsEnabled = val; ConfigManager.SaveConfig(); };
        cheatsGrid.AddChild(_infStarsCheck);

        _keepBlockCheck = new CheckBox { Text = " Keep Block Between Turns (Block persists across turns)" };
        _keepBlockCheck.Toggled += val => { if (_isLoadingSettings) return; RuntimeStateManager.KeepBlockEnabled = val; ConfigManager.SaveConfig(); };
        cheatsGrid.AddChild(_keepBlockCheck);

        _noEtherealExhaustCheck = new CheckBox { Text = " No Ethereal Exhaust (Ethereal cards stay in hand)" };
        _noEtherealExhaustCheck.Toggled += val => { if (_isLoadingSettings) return; RuntimeStateManager.NoEtherealExhaustEnabled = val; ConfigManager.SaveConfig(); };
        cheatsGrid.AddChild(_noEtherealExhaustCheck);

        _noCardAfflictionsCheck = new CheckBox { Text = " No Card Afflictions (Block enemy card afflictions)" };
        _noCardAfflictionsCheck.Toggled += val => { if (_isLoadingSettings) return; RuntimeStateManager.NoCardAfflictionsEnabled = val; ConfigManager.SaveConfig(); };
        cheatsGrid.AddChild(_noCardAfflictionsCheck);

        var drawRow = new HBoxContainer();
        drawRow.AddChild(new Label { Text = "Bonus Card Draw per Turn: ", CustomMinimumSize = new Vector2(200, 0) });
        _bonusDrawSpin = new SpinBox { MinValue = 0, MaxValue = 10, Value = 0 }.MakeNumericOnly();
        _bonusDrawSpin.ValueChanged += val => { if (_isLoadingSettings) return; ConfigManager.Current.CombatSandbox.BonusDrawPerTurn = (int)val; ConfigManager.SaveConfig(); };
        drawRow.AddChild(_bonusDrawSpin);
        cheatsGrid.AddChild(drawRow);

        rootVbox.AddChild(CreateSectionCard("Real-Time Combat Cheats", cheatsBox, new Color(1f, 0.45f, 0.45f)));

        var actionsBox = new VBoxContainer();
        actionsBox.AddThemeConstantOverride("separation", 10);

        var actionGrid = new GridContainer
        {
            Columns = 3,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        actionGrid.AddThemeConstantOverride("h_separation", 12);
        actionGrid.AddThemeConstantOverride("v_separation", 8);

        var killAllBtn = new Button 
        { 
            Text = " Kill All Enemies Now ",
            CustomMinimumSize = new Vector2(180, 38)
        };
        killAllBtn.Pressed += CombatDirector.KillAllEnemies;

        var draw3Btn = new Button 
        { 
            Text = " Draw 3 Cards ",
            CustomMinimumSize = new Vector2(180, 38)
        };
        draw3Btn.Pressed += () => CombatDirector.DrawCards(3);

        var energy3Btn = new Button 
        { 
            Text = " +3 Energy ",
            CustomMinimumSize = new Vector2(180, 38)
        };
        energy3Btn.Pressed += () => CombatDirector.AddEnergy(3);

        actionGrid.AddChild(killAllBtn);
        actionGrid.AddChild(draw3Btn);
        actionGrid.AddChild(energy3Btn);

        var endTurnBtn = new Button
        {
            Text = " End Turn ",
            CustomMinimumSize = new Vector2(180, 38)
        };
        endTurnBtn.Pressed += CombatDirector.EndTurn;
        actionGrid.AddChild(endTurnBtn);

        var stars3Btn = new Button
        {
            Text = " +3 Stars ",
            CustomMinimumSize = new Vector2(180, 38)
        };
        stars3Btn.Pressed += () => CombatDirector.AddStars(3);
        actionGrid.AddChild(stars3Btn);

        var block10Btn = new Button
        {
            Text = " +10 Block ",
            CustomMinimumSize = new Vector2(180, 38)
        };
        block10Btn.Pressed += () =>
        {
            var player = GameHelper.GetActivePlayer();
            if (player?.Creature != null)
            {
                CombatDirector.AddBlock(player.Creature, 10);
            }
        };
        actionGrid.AddChild(block10Btn);

        var orbSlotBtn = new Button
        {
            Text = " +1 Orb Slot ",
            CustomMinimumSize = new Vector2(180, 38)
        };
        orbSlotBtn.Pressed += () => CombatDirector.AddOrbSlots(1);
        actionGrid.AddChild(orbSlotBtn);

        var evokeOrbBtn = new Button
        {
            Text = " Evoke Orb ",
            CustomMinimumSize = new Vector2(180, 38)
        };
        evokeOrbBtn.Pressed += () => CombatDirector.EvokeNextOrb();
        actionGrid.AddChild(evokeOrbBtn);

        var summonOstyBtn = new Button
        {
            Text = " Summon Osty +10 ",
            CustomMinimumSize = new Vector2(180, 38)
        };
        summonOstyBtn.Pressed += () => CombatDirector.SummonOsty(10);
        actionGrid.AddChild(summonOstyBtn);

        actionsBox.AddChild(actionGrid);

        var orbRow = new HBoxContainer();
        orbRow.AddThemeConstantOverride("separation", 10);
        orbRow.AddChild(new Label { Text = "Orb Type: ", CustomMinimumSize = new Vector2(85, 0) });

        _orbSelectOption = new OptionButton { CustomMinimumSize = new Vector2(220, 34), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        var allOrbs = GameHelper.GetAllOrbInfos();
        for (int i = 0; i < allOrbs.Count; i++)
        {
            var orb = allOrbs[i];
            _orbSelectOption.AddItem(orb.DisplayName, i);
            _orbSelectOption.SetItemMetadata(i, orb.Id);
            if (!string.IsNullOrEmpty(orb.Description))
            {
                _orbSelectOption.SetItemTooltip(i, orb.Description);
            }
        }
        orbRow.AddChild(_orbSelectOption);

        var channelOrbBtn = new Button
        {
            Text = " Channel Orb ",
            CustomMinimumSize = new Vector2(160, 34)
        };
        channelOrbBtn.Pressed += () =>
        {
            if (_orbSelectOption == null || _orbSelectOption.ItemCount == 0 || _orbSelectOption.Selected < 0) return;
            string orbId = _orbSelectOption.GetItemMetadata(_orbSelectOption.Selected).AsString();
            if (!string.IsNullOrEmpty(orbId))
            {
                CombatDirector.ChannelOrb(orbId);
            }
        };
        orbRow.AddChild(channelOrbBtn);
        actionsBox.AddChild(orbRow);

        rootVbox.AddChild(CreateSectionCard("Immediate Combat Actions", actionsBox, new Color(1f, 0.75f, 0.3f)));

        return scroll;
    }

    private Control BuildPlayerStatusSubTab()
    {
        var scroll = new ScrollContainer 
        { 
            Name = "Player Status Effects", 
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, 
            SizeFlagsVertical = Control.SizeFlags.ExpandFill 
        };
        var vbox = new VBoxContainer 
        { 
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, 
            SizeFlagsVertical = Control.SizeFlags.ExpandFill 
        };
        vbox.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(vbox);

        var activeBox = new VBoxContainer();
        activeBox.AddThemeConstantOverride("separation", 8);

        var activeTopBar = new HBoxContainer();
        var activeTitle = new Label { Text = "Current Active Buffs & Debuffs on Player:", Modulate = new Color(0.4f, 0.95f, 0.6f), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        activeTopBar.AddChild(activeTitle);

        var clearAllPlayerPowersBtn = new Button { Text = " Clear All Player Statuses " };
        clearAllPlayerPowersBtn.Pressed += () =>
        {
            var player = GameHelper.GetActivePlayer();
            if (player?.Creature != null)
            {
                StatusDirector.ClearAllStatuses(player.Creature);
                RefreshRealTimeStatusTabs();
            }
        };
        activeTopBar.AddChild(clearAllPlayerPowersBtn);
        activeBox.AddChild(activeTopBar);

        _playerActiveStatusesGrid = new GridContainer
        {
            Columns = 3,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _playerActiveStatusesGrid.AddThemeConstantOverride("h_separation", 8);
        _playerActiveStatusesGrid.AddThemeConstantOverride("v_separation", 8);
        activeBox.AddChild(_playerActiveStatusesGrid);

        vbox.AddChild(CreateSectionCard("Active Player Powers", activeBox, new Color(0.4f, 0.85f, 1f)));

        var applyBox = new VBoxContainer();
        applyBox.AddThemeConstantOverride("separation", 8);

        var filterRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        filterRow.AddThemeConstantOverride("separation", 8);

        var searchInput = new LineEdit
        {
            PlaceholderText = "Search status effects (e.g. 'Weak', 'Frail', 'Vulnerable', 'Strength', 'Dexterity', 'Poison')...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        filterRow.AddChild(searchInput);

        var typeOption = new OptionButton { CustomMinimumSize = new Vector2(130, 0) };
        typeOption.AddItem("All Types", 0);
        typeOption.AddItem("Buffs Only", 1);
        typeOption.AddItem("Debuffs Only", 2);
        filterRow.AddChild(typeOption);

        var amountRow = new HBoxContainer();
        amountRow.AddChild(new Label { Text = "Amount: " });
        _playerStatusAmountSpin = new SpinBox { MinValue = 1, MaxValue = 999, Step = 1, Value = 1, CustomMinimumSize = new Vector2(85, 0) }.MakeNumericOnly();
        amountRow.AddChild(_playerStatusAmountSpin);
        filterRow.AddChild(amountRow);

        applyBox.AddChild(filterRow);

        var statusScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 260),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        applyBox.AddChild(statusScroll);

        var grid = new GridContainer
        {
            Columns = 4,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        statusScroll.AddChild(grid);

        _availablePlayerStatusEntries.Clear();
        var allPowers = GameHelper.GetAllPowerInfos();

        foreach (var power in allPowers)
        {
            var card = new FormattedTooltipPanel { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var cardStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.11f, 0.13f, 0.17f, 0.95f),
                BorderColor = GameHelper.GetPowerTypeColor(power.Type) * 0.65f,
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 4,
                CornerRadiusTopRight = 4,
                CornerRadiusBottomLeft = 4,
                CornerRadiusBottomRight = 4,
                ContentMarginLeft = 6,
                ContentMarginRight = 6,
                ContentMarginTop = 6,
                ContentMarginBottom = 6
            };
            card.AddThemeStyleboxOverride("panel", cardStyle);

            var hCardBox = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            hCardBox.AddThemeConstantOverride("separation", 6);

            var iconTex = GameHelper.GetPowerIcon(power.CanonicalInstance);
            if (iconTex != null)
            {
                var iconRect = new TextureRect
                {
                    Texture = iconTex,
                    CustomMinimumSize = new Vector2(28, 28),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = Control.MouseFilterEnum.Pass
                };
                hCardBox.AddChild(iconRect);
            }

            var textVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
            string fullTooltip = GameHelper.GetPowerFullTooltip(power.CanonicalInstance);
            card.TooltipText = fullTooltip;

            var titleLbl = new FormattedTooltipLabel
            {
                Text = power.DisplayName,
                Modulate = GameHelper.GetPowerTypeColor(power.Type),
                ClipText = true,
                CustomMinimumSize = new Vector2(90, 0),
                TooltipText = fullTooltip
            };
            textVBox.AddChild(titleLbl);

            var metaLbl = new Label
            {
                Text = $"{power.Type} • {power.StackType}",
                Modulate = new Color(0.6f, 0.65f, 0.72f, 0.8f),
                ClipText = true,
                MouseFilter = Control.MouseFilterEnum.Pass
            };
            textVBox.AddChild(metaLbl);

            hCardBox.AddChild(textVBox);

            var applyBtn = new Button
            {
                Text = " + ",
                TooltipText = $"Apply '{power.DisplayName}' to player",
                CustomMinimumSize = new Vector2(34, 28)
            };
            string capturedId = power.TypeName;
            applyBtn.Pressed += () =>
            {
                var player = GameHelper.GetActivePlayer();
                if (player?.Creature != null)
                {
                    int amt = _playerStatusAmountSpin != null ? (int)_playerStatusAmountSpin.Value : 1;
                    StatusDirector.ApplyStatus(player.Creature, capturedId, amt);
                    RefreshRealTimeStatusTabs();
                }
                else
                {
                    int amt = _playerStatusAmountSpin != null ? (int)_playerStatusAmountSpin.Value : 1;
                    GameHelper.ExecuteConsoleCommand($"power {capturedId} {amt}");
                    RefreshRealTimeStatusTabs();
                }
            };
            hCardBox.AddChild(applyBtn);

            card.AddChild(hCardBox);
            grid.AddChild(card);

            _availablePlayerStatusEntries.Add(new ItemEntry(power.TypeName, power.DisplayName, card, titleLbl, power.Type.ToString(), power.Description));
        }

        void ApplyFilter()
        {
            string query = searchInput.Text.Trim();
            int typeIdx = typeOption.Selected;

            foreach (var entry in _availablePlayerStatusEntries)
            {
                bool matchesQuery = string.IsNullOrEmpty(query) ||
                    entry.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    entry.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(entry.Description) && entry.Description.Contains(query, StringComparison.OrdinalIgnoreCase));

                bool matchesType = typeIdx == 0 ||
                    (typeIdx == 1 && entry.Rarity.Equals("Buff", StringComparison.OrdinalIgnoreCase)) ||
                    (typeIdx == 2 && entry.Rarity.Equals("Debuff", StringComparison.OrdinalIgnoreCase));

                entry.Card.Visible = matchesQuery && matchesType;
            }
        }

        searchInput.TextChanged += _ => ApplyFilter();
        typeOption.ItemSelected += _ => ApplyFilter();

        vbox.AddChild(CreateSectionCard("Apply Status Effects (Buffs & Debuffs)", applyBox, new Color(0.45f, 0.95f, 0.65f)));

        return scroll;
    }

    private Control BuildEnemyStatusSubTab()
    {
        var scroll = new ScrollContainer 
        { 
            Name = "Enemy Status Effects", 
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, 
            SizeFlagsVertical = Control.SizeFlags.ExpandFill 
        };
        var vbox = new VBoxContainer 
        { 
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, 
            SizeFlagsVertical = Control.SizeFlags.ExpandFill 
        };
        vbox.AddThemeConstantOverride("separation", 14);
        scroll.AddChild(vbox);

        var activeBox = new VBoxContainer();
        activeBox.AddThemeConstantOverride("separation", 8);

        var topBar = new HBoxContainer();
        topBar.AddThemeConstantOverride("separation", 10);

        topBar.AddChild(new Label { Text = "Target Enemy: ", CustomMinimumSize = new Vector2(105, 0) });
        _enemyOptionButton = new OptionButton { CustomMinimumSize = new Vector2(250, 0), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        _enemyOptionButton.AddItem("All Active Enemies", 0);
        _enemyOptionButton.ItemSelected += _ => RefreshEnemyActiveStatusesGrid();
        topBar.AddChild(_enemyOptionButton);

        var killEnemyBtn = new Button 
        { 
            Text = " Kill Selected Enemy ",
            TooltipText = "Instantly kill the selected enemy (or all active enemies if 'All' is selected)",
            CustomMinimumSize = new Vector2(160, 0)
        };
        killEnemyBtn.Pressed += () =>
        {
            var enemies = GameHelper.GetActiveCombatEnemies();
            if (enemies == null || enemies.Count == 0)
            {
                ModLogger.Warn("Cannot kill enemy: no active combat enemies.");
                return;
            }

            int selected = _enemyOptionButton?.Selected ?? 0;
            if (selected <= 0)
            {
                CombatDirector.KillAllEnemies();
            }
            else
            {
                int enemyIdx = selected - 1;
                if (enemyIdx >= 0 && enemyIdx < enemies.Count)
                {
                    var target = enemies[enemyIdx];
                    if (target != null && !target.IsDead)
                    {
                        CombatDirector.KillEnemy(target);
                    }
                }
            }
            RefreshRealTimeStatusTabs();
        };
        topBar.AddChild(killEnemyBtn);

        var clearAllEnemyPowersBtn = new Button { Text = " Clear Enemy Statuses " };
        clearAllEnemyPowersBtn.Pressed += () =>
        {
            var enemies = GameHelper.GetActiveCombatEnemies();
            if (enemies != null)
            {
                int selected = _enemyOptionButton?.Selected ?? 0;
                if (selected <= 0)
                {
                    foreach (var e in enemies)
                    {
                        if (e != null && !e.IsDead) StatusDirector.ClearAllStatuses(e);
                    }
                }
                else
                {
                    int enemyIdx = selected - 1;
                    if (enemyIdx >= 0 && enemyIdx < enemies.Count)
                    {
                        var e = enemies[enemyIdx];
                        if (e != null && !e.IsDead)
                        {
                            StatusDirector.ClearAllStatuses(e);
                        }
                    }
                }
                RefreshRealTimeStatusTabs();
            }
        };
        topBar.AddChild(clearAllEnemyPowersBtn);
        activeBox.AddChild(topBar);

        var hpBlockBar = new HBoxContainer();
        hpBlockBar.AddThemeConstantOverride("separation", 8);
        hpBlockBar.AddChild(new Label { Text = "HP / Block Amount: ", CustomMinimumSize = new Vector2(130, 0) });
        _enemyHpBlockAmountSpin = new SpinBox { MinValue = 0, MaxValue = 99999, Step = 10, Value = 20, CustomMinimumSize = new Vector2(110, 0) }.MakeNumericOnly();
        hpBlockBar.AddChild(_enemyHpBlockAmountSpin);

        var setHpBtn = new Button { Text = " Set HP ", CustomMinimumSize = new Vector2(90, 30) };
        setHpBtn.Pressed += () => ApplyToTargetedEnemies(enemy =>
        {
            int amt = _enemyHpBlockAmountSpin != null ? (int)_enemyHpBlockAmountSpin.Value : 1;
            CombatDirector.SetEnemyHp(enemy, amt);
        });
        hpBlockBar.AddChild(setHpBtn);

        var dmgEnemyBtn = new Button { Text = " Damage ", CustomMinimumSize = new Vector2(95, 30) };
        dmgEnemyBtn.Pressed += () => ApplyToTargetedEnemies(enemy =>
        {
            int amt = _enemyHpBlockAmountSpin != null ? (int)_enemyHpBlockAmountSpin.Value : 0;
            if (amt > 0) CombatDirector.DamageEnemy(enemy, amt);
        });
        hpBlockBar.AddChild(dmgEnemyBtn);

        var healEnemyBtn = new Button { Text = " Heal ", CustomMinimumSize = new Vector2(85, 30) };
        healEnemyBtn.Pressed += () => ApplyToTargetedEnemies(enemy =>
        {
            int amt = _enemyHpBlockAmountSpin != null ? (int)_enemyHpBlockAmountSpin.Value : 0;
            if (amt > 0) CombatDirector.HealEnemy(enemy, amt);
        });
        hpBlockBar.AddChild(healEnemyBtn);

        var addBlockEnemyBtn = new Button { Text = " +Block ", CustomMinimumSize = new Vector2(90, 30) };
        addBlockEnemyBtn.Pressed += () => ApplyToTargetedEnemies(enemy =>
        {
            int amt = _enemyHpBlockAmountSpin != null ? (int)_enemyHpBlockAmountSpin.Value : 0;
            if (amt > 0) CombatDirector.AddBlock(enemy, amt);
        });
        hpBlockBar.AddChild(addBlockEnemyBtn);

        activeBox.AddChild(hpBlockBar);

        _enemyStatusNoticeLabel = new Label
        {
            Text = "Note: Active combat enemies will be listed here during battle encounters.",
            Modulate = new Color(0.7f, 0.75f, 0.85f, 0.8f),
            Visible = false
        };
        activeBox.AddChild(_enemyStatusNoticeLabel);

        _enemyActiveStatusesGrid = new GridContainer
        {
            Columns = 3,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        _enemyActiveStatusesGrid.AddThemeConstantOverride("h_separation", 8);
        _enemyActiveStatusesGrid.AddThemeConstantOverride("v_separation", 8);
        activeBox.AddChild(_enemyActiveStatusesGrid);

        vbox.AddChild(CreateSectionCard("Target Enemy Status Effects", activeBox, new Color(1f, 0.55f, 0.45f)));

        var applyBox = new VBoxContainer();
        applyBox.AddThemeConstantOverride("separation", 8);

        var filterRow = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        filterRow.AddThemeConstantOverride("separation", 8);

        var searchInput = new LineEdit
        {
            PlaceholderText = "Search status effects to inflict on enemy (e.g. 'Weak', 'Vulnerable', 'Poison', 'Frail')...",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        filterRow.AddChild(searchInput);

        var typeOption = new OptionButton { CustomMinimumSize = new Vector2(130, 0) };
        typeOption.AddItem("All Types", 0);
        typeOption.AddItem("Debuffs Only", 1);
        typeOption.AddItem("Buffs Only", 2);
        filterRow.AddChild(typeOption);

        var amountRow = new HBoxContainer();
        amountRow.AddChild(new Label { Text = "Amount: " });
        _enemyStatusAmountSpin = new SpinBox { MinValue = 1, MaxValue = 999, Step = 1, Value = 1, CustomMinimumSize = new Vector2(85, 0) }.MakeNumericOnly();
        amountRow.AddChild(_enemyStatusAmountSpin);
        filterRow.AddChild(amountRow);

        applyBox.AddChild(filterRow);

        var statusScroll = new ScrollContainer
        {
            CustomMinimumSize = new Vector2(0, 260),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        applyBox.AddChild(statusScroll);

        var grid = new GridContainer
        {
            Columns = 4,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);
        statusScroll.AddChild(grid);

        _availableEnemyStatusEntries.Clear();
        var allPowers = GameHelper.GetAllPowerInfos();

        foreach (var power in allPowers)
        {
            var card = new FormattedTooltipPanel { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            var cardStyle = new StyleBoxFlat
            {
                BgColor = new Color(0.11f, 0.13f, 0.17f, 0.95f),
                BorderColor = GameHelper.GetPowerTypeColor(power.Type) * 0.65f,
                BorderWidthLeft = 1,
                BorderWidthRight = 1,
                BorderWidthTop = 1,
                BorderWidthBottom = 1,
                CornerRadiusTopLeft = 4,
                CornerRadiusTopRight = 4,
                CornerRadiusBottomLeft = 4,
                CornerRadiusBottomRight = 4,
                ContentMarginLeft = 6,
                ContentMarginRight = 6,
                ContentMarginTop = 6,
                ContentMarginBottom = 6
            };
            card.AddThemeStyleboxOverride("panel", cardStyle);

            var hCardBox = new HBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
            hCardBox.AddThemeConstantOverride("separation", 6);

            var iconTex = GameHelper.GetPowerIcon(power.CanonicalInstance);
            if (iconTex != null)
            {
                var iconRect = new TextureRect
                {
                    Texture = iconTex,
                    CustomMinimumSize = new Vector2(28, 28),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                    MouseFilter = Control.MouseFilterEnum.Pass
                };
                hCardBox.AddChild(iconRect);
            }

            var textVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
            string fullTooltip = GameHelper.GetPowerFullTooltip(power.CanonicalInstance);
            card.TooltipText = fullTooltip;

            var titleLbl = new FormattedTooltipLabel
            {
                Text = power.DisplayName,
                Modulate = GameHelper.GetPowerTypeColor(power.Type),
                ClipText = true,
                CustomMinimumSize = new Vector2(90, 0),
                TooltipText = fullTooltip
            };
            textVBox.AddChild(titleLbl);

            var metaLbl = new Label
            {
                Text = $"{power.Type} • {power.StackType}",
                Modulate = new Color(0.6f, 0.65f, 0.72f, 0.8f),
                ClipText = true,
                MouseFilter = Control.MouseFilterEnum.Pass
            };
            textVBox.AddChild(metaLbl);

            hCardBox.AddChild(textVBox);

            var applyBtn = new Button
            {
                Text = " + ",
                TooltipText = $"Apply '{power.DisplayName}' to target enemy",
                CustomMinimumSize = new Vector2(34, 28)
            };
            string capturedId = power.TypeName;
            applyBtn.Pressed += () =>
            {
                var enemies = GameHelper.GetActiveCombatEnemies();
                int amt = _enemyStatusAmountSpin != null ? (int)_enemyStatusAmountSpin.Value : 1;

                if (enemies != null && enemies.Count > 0)
                {
                    int selected = _enemyOptionButton?.Selected ?? 0;
                    if (selected <= 0)
                    {
                        foreach (var enemy in enemies)
                        {
                            if (enemy != null && !enemy.IsDead)
                            {
                                StatusDirector.ApplyStatus(enemy, capturedId, amt);
                            }
                        }
                    }
                    else
                    {
                        int enemyIdx = selected - 1;
                        if (enemyIdx >= 0 && enemyIdx < enemies.Count)
                        {
                            var target = enemies[enemyIdx];
                            if (target != null && !target.IsDead)
                            {
                                StatusDirector.ApplyStatus(target, capturedId, amt);
                            }
                        }
                    }
                    RefreshRealTimeStatusTabs();
                }
                else
                {
                    ModLogger.Warn("Cannot apply enemy status effect: no active combat enemies.");
                }
            };
            hCardBox.AddChild(applyBtn);

            card.AddChild(hCardBox);
            grid.AddChild(card);

            _availableEnemyStatusEntries.Add(new ItemEntry(power.TypeName, power.DisplayName, card, titleLbl, power.Type.ToString(), power.Description));
        }

        void ApplyFilter()
        {
            string query = searchInput.Text.Trim();
            int typeIdx = typeOption.Selected;

            foreach (var entry in _availableEnemyStatusEntries)
            {
                bool matchesQuery = string.IsNullOrEmpty(query) ||
                    entry.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    entry.Id.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    (!string.IsNullOrEmpty(entry.Description) && entry.Description.Contains(query, StringComparison.OrdinalIgnoreCase));

                bool matchesType = typeIdx == 0 ||
                    (typeIdx == 1 && entry.Rarity.Equals("Debuff", StringComparison.OrdinalIgnoreCase)) ||
                    (typeIdx == 2 && entry.Rarity.Equals("Buff", StringComparison.OrdinalIgnoreCase));

                entry.Card.Visible = matchesQuery && matchesType;
            }
        }

        searchInput.TextChanged += _ => ApplyFilter();
        typeOption.ItemSelected += _ => ApplyFilter();

        vbox.AddChild(CreateSectionCard("Apply Status Effects to Enemy", applyBox, new Color(1f, 0.45f, 0.45f)));

        return scroll;
    }

    private void RefreshRealTimeStatusTabs()
    {
        if (_dialogPanel == null || !_dialogPanel.Visible) return;

        if (_playerActiveStatusesGrid != null && GodotObject.IsInstanceValid(_playerActiveStatusesGrid))
        {
            foreach (var child in _playerActiveStatusesGrid.GetChildren())
            {
                child.QueueFree();
            }

            var player = GameHelper.GetActivePlayer();
            var powers = StatusDirector.GetActiveStatuses(player?.Creature);

            if (powers != null && powers.Count > 0)
            {
                foreach (var power in powers)
                {
                    if (power == null) continue;

                    var card = new FormattedTooltipPanel { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                    var cardStyle = new StyleBoxFlat
                    {
                        BgColor = new Color(0.12f, 0.15f, 0.20f, 0.95f),
                        BorderColor = GameHelper.GetPowerTypeColor(power.Type) * 0.8f,
                        BorderWidthLeft = 2,
                        BorderWidthRight = 1,
                        BorderWidthTop = 1,
                        BorderWidthBottom = 1,
                        CornerRadiusTopLeft = 4,
                        CornerRadiusTopRight = 4,
                        CornerRadiusBottomLeft = 4,
                        CornerRadiusBottomRight = 4,
                        ContentMarginLeft = 8,
                        ContentMarginRight = 8,
                        ContentMarginTop = 6,
                        ContentMarginBottom = 6
                    };
                    card.AddThemeStyleboxOverride("panel", cardStyle);

                    var hBox = new HBoxContainer();
                    hBox.AddThemeConstantOverride("separation", 8);

                    var iconTex = GameHelper.GetPowerIcon(power);
                    if (iconTex != null)
                    {
                        var iconRect = new TextureRect
                        {
                            Texture = iconTex,
                            CustomMinimumSize = new Vector2(28, 28),
                            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                            MouseFilter = Control.MouseFilterEnum.Pass
                        };
                        hBox.AddChild(iconRect);
                    }

                    var textVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
                    string fullTooltip = GameHelper.GetPowerFullTooltip(power);
                    card.TooltipText = fullTooltip;

                    string rawTitle = power.Title?.GetFormattedText() ?? "";
                    string title = !string.IsNullOrWhiteSpace(rawTitle) ? GameHelper.CleanBbCode(rawTitle) : power.GetType().Name;

                    var titleLbl = new FormattedTooltipLabel
                    {
                        Text = $"{title} (Amount: {power.Amount})",
                        Modulate = GameHelper.GetPowerTypeColor(power.Type),
                        ClipText = true,
                        CustomMinimumSize = new Vector2(90, 0),
                        TooltipText = fullTooltip
                    };
                    textVBox.AddChild(titleLbl);

                    hBox.AddChild(textVBox);

                    var minusBtn = new Button { Text = " -1 ", CustomMinimumSize = new Vector2(30, 26) };
                    var capturedPower = power;
                    minusBtn.Pressed += () =>
                    {
                        if (player?.Creature != null)
                        {
                            StatusDirector.ModifyStatusAmount(player.Creature, capturedPower, -1);
                            RefreshRealTimeStatusTabs();
                        }
                    };
                    hBox.AddChild(minusBtn);

                    var plusBtn = new Button { Text = " +1 ", CustomMinimumSize = new Vector2(30, 26) };
                    plusBtn.Pressed += () =>
                    {
                        if (player?.Creature != null)
                        {
                            StatusDirector.ModifyStatusAmount(player.Creature, capturedPower, +1);
                            RefreshRealTimeStatusTabs();
                        }
                    };
                    hBox.AddChild(plusBtn);

                    var removeBtn = new Button { Text = " X ", TooltipText = "Remove power", CustomMinimumSize = new Vector2(28, 26) };
                    removeBtn.Pressed += () =>
                    {
                        if (player?.Creature != null)
                        {
                            StatusDirector.RemoveStatus(player.Creature, capturedPower);
                            RefreshRealTimeStatusTabs();
                        }
                    };
                    hBox.AddChild(removeBtn);

                    card.AddChild(hBox);
                    _playerActiveStatusesGrid.AddChild(card);
                }
            }
            else
            {
                var emptyCard = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                var emptyLbl = new Label { Text = "[ No active buffs or debuffs on player ]", Modulate = new Color(0.55f, 0.6f, 0.7f) };
                emptyCard.AddChild(emptyLbl);
                _playerActiveStatusesGrid.AddChild(emptyCard);
            }
        }

        var enemies = GameHelper.GetActiveCombatEnemies();
        bool inCombat = enemies != null && enemies.Count > 0;

        if (_enemyStatusNoticeLabel != null)
        {
            _enemyStatusNoticeLabel.Visible = !inCombat;
        }

        UpdateEnemyDropdown(enemies, inCombat);
        RefreshEnemyActiveStatusesGrid();
    }

    private void UpdateEnemyDropdown(System.Collections.Generic.IReadOnlyList<MegaCrit.Sts2.Core.Entities.Creatures.Creature>? enemies, bool inCombat)
    {
        if (_enemyOptionButton == null || !GodotObject.IsInstanceValid(_enemyOptionButton)) return;

        try
        {
            int currentSelected = _enemyOptionButton.Selected;
            int expectedItemCount = (inCombat && enemies != null) ? enemies.Count + 1 : 1;

            if (_enemyOptionButton.ItemCount == expectedItemCount)
            {
                _enemyOptionButton.SetItemText(0, "All Active Enemies");
                if (inCombat && enemies != null)
                {
                    for (int e = 0; e < enemies.Count; e++)
                    {
                        var enemy = enemies[e];
                        string monsterName = enemy?.Monster?.Id.Entry ?? enemy?.GetType().Name ?? $"Enemy #{e + 1}";
                        string cleanName = GameHelper.FormatPascalOrSnakeToWords(monsterName);
                        int hp = enemy != null ? (int)enemy.CurrentHp : 0;
                        int maxHp = enemy != null ? (int)enemy.MaxHp : 0;
                        _enemyOptionButton.SetItemText(e + 1, $"Enemy #{e + 1}: {cleanName} (HP: {hp}/{maxHp})");
                    }
                }
                return;
            }

            _enemyOptionButton.Clear();
            _enemyOptionButton.AddItem("All Active Enemies", 0);

            if (inCombat && enemies != null)
            {
                for (int e = 0; e < enemies.Count; e++)
                {
                    var enemy = enemies[e];
                    string monsterName = enemy?.Monster?.Id.Entry ?? enemy?.GetType().Name ?? $"Enemy #{e + 1}";
                    string cleanName = GameHelper.FormatPascalOrSnakeToWords(monsterName);
                    int hp = enemy != null ? (int)enemy.CurrentHp : 0;
                    int maxHp = enemy != null ? (int)enemy.MaxHp : 0;
                    _enemyOptionButton.AddItem($"Enemy #{e + 1}: {cleanName} (HP: {hp}/{maxHp})", e + 1);
                }
            }

            if (currentSelected >= 0 && currentSelected < _enemyOptionButton.ItemCount)
            {
                _enemyOptionButton.Select(currentSelected);
            }
            else
            {
                _enemyOptionButton.Select(0);
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("UpdateEnemyDropdown notice", ex);
        }
    }

    private void RefreshEnemyActiveStatusesGrid()
    {
        if (_enemyActiveStatusesGrid == null || !GodotObject.IsInstanceValid(_enemyActiveStatusesGrid)) return;

        try
        {
            foreach (var child in _enemyActiveStatusesGrid.GetChildren())
            {
                _enemyActiveStatusesGrid.RemoveChild(child);
                child.QueueFree();
            }

            var enemies = GameHelper.GetActiveCombatEnemies();
            bool inCombat = enemies != null && enemies.Count > 0;

            if (!inCombat || enemies == null)
            {
                var noCombatCard = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                var noCombatLbl = new Label { Text = "[ Not in active battle — Enemy statuses appear during combat encounters ]", Modulate = new Color(0.55f, 0.6f, 0.7f) };
                noCombatCard.AddChild(noCombatLbl);
                _enemyActiveStatusesGrid.AddChild(noCombatCard);
                return;
            }

            int selected = _enemyOptionButton?.Selected ?? 0;
            var targetEnemies = new List<MegaCrit.Sts2.Core.Entities.Creatures.Creature>();
            if (selected <= 0)
            {
                targetEnemies.AddRange(enemies.Where(e => e != null && !e.IsDead));
            }
            else
            {
                int enemyIdx = selected - 1;
                if (enemyIdx >= 0 && enemyIdx < enemies.Count)
                {
                    var target = enemies[enemyIdx];
                    if (target != null && !target.IsDead)
                    {
                        targetEnemies.Add(target);
                    }
                }
            }

            int totalDisplayed = 0;
            foreach (var enemy in targetEnemies)
            {
                if (enemy == null) continue;
                var ePowers = StatusDirector.GetActiveStatuses(enemy);
                if (ePowers == null || ePowers.Count == 0) continue;

                string monsterName = enemy.Monster?.Id.Entry ?? enemy.GetType().Name;
                string cleanName = GameHelper.FormatPascalOrSnakeToWords(monsterName);

                foreach (var power in ePowers)
                {
                    if (power == null) continue;
                    totalDisplayed++;

                    var card = new FormattedTooltipPanel { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                    var cardStyle = new StyleBoxFlat
                    {
                        BgColor = new Color(0.12f, 0.15f, 0.20f, 0.95f),
                        BorderColor = GameHelper.GetPowerTypeColor(power.Type) * 0.8f,
                        BorderWidthLeft = 2,
                        BorderWidthRight = 1,
                        BorderWidthTop = 1,
                        BorderWidthBottom = 1,
                        CornerRadiusTopLeft = 4,
                        CornerRadiusTopRight = 4,
                        CornerRadiusBottomLeft = 4,
                        CornerRadiusBottomRight = 4,
                        ContentMarginLeft = 8,
                        ContentMarginRight = 8,
                        ContentMarginTop = 6,
                        ContentMarginBottom = 6
                    };
                    card.AddThemeStyleboxOverride("panel", cardStyle);

                    var hBox = new HBoxContainer();
                    hBox.AddThemeConstantOverride("separation", 8);

                    var iconTex = GameHelper.GetPowerIcon(power);
                    if (iconTex != null)
                    {
                        var iconRect = new TextureRect
                        {
                            Texture = iconTex,
                            CustomMinimumSize = new Vector2(28, 28),
                            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                            MouseFilter = Control.MouseFilterEnum.Pass
                        };
                        hBox.AddChild(iconRect);
                    }

                    var textVBox = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Pass };
                    string fullTooltip = "";
                    try { fullTooltip = GameHelper.GetPowerFullTooltip(power); } catch { }
                    card.TooltipText = fullTooltip;

                    string rawTitle = "";
                    try { rawTitle = power.Title?.GetFormattedText() ?? ""; } catch { }
                    string title = !string.IsNullOrWhiteSpace(rawTitle) ? GameHelper.CleanBbCode(rawTitle) : power.GetType().Name;

                    var titleLbl = new FormattedTooltipLabel
                    {
                        Text = $"{cleanName} • {title} (Amount: {power.Amount})",
                        Modulate = GameHelper.GetPowerTypeColor(power.Type),
                        ClipText = true,
                        CustomMinimumSize = new Vector2(90, 0),
                        TooltipText = fullTooltip
                    };
                    textVBox.AddChild(titleLbl);

                    hBox.AddChild(textVBox);

                    var minusBtn = new Button { Text = " -1 ", CustomMinimumSize = new Vector2(30, 26) };
                    var capturedEnemy = enemy;
                    var capturedPower = power;
                    minusBtn.Pressed += () =>
                    {
                        StatusDirector.ModifyStatusAmount(capturedEnemy, capturedPower, -1);
                        RefreshRealTimeStatusTabs();
                    };
                    hBox.AddChild(minusBtn);

                    var plusBtn = new Button { Text = " +1 ", CustomMinimumSize = new Vector2(32, 28) };
                    plusBtn.Pressed += () =>
                    {
                        StatusDirector.ModifyStatusAmount(capturedEnemy, capturedPower, +1);
                        RefreshRealTimeStatusTabs();
                    };
                    hBox.AddChild(plusBtn);

                    var removeBtn = new Button { Text = " X ", TooltipText = "Remove power from enemy", CustomMinimumSize = new Vector2(30, 28) };
                    removeBtn.Pressed += () =>
                    {
                        StatusDirector.RemoveStatus(capturedEnemy, capturedPower);
                        RefreshRealTimeStatusTabs();
                    };
                    hBox.AddChild(removeBtn);

                    card.AddChild(hBox);
                    _enemyActiveStatusesGrid.AddChild(card);
                }
            }

            if (totalDisplayed == 0)
            {
                var emptyCard = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
                var emptyLbl = new Label { Text = "[ No active buffs or debuffs on selected enemy target ]", Modulate = new Color(0.55f, 0.6f, 0.7f) };
                emptyCard.AddChild(emptyLbl);
                _enemyActiveStatusesGrid.AddChild(emptyCard);
            }
        }
        catch (Exception ex)
        {
            ModLogger.Error("RefreshEnemyActiveStatusesGrid error", ex);
        }
    }

    private void ApplyToTargetedEnemies(Action<MegaCrit.Sts2.Core.Entities.Creatures.Creature> action)
    {
        var enemies = GameHelper.GetActiveCombatEnemies();
        if (enemies == null || enemies.Count == 0)
        {
            ModLogger.Warn("No active combat enemies targeted.");
            return;
        }

        int selected = _enemyOptionButton?.Selected ?? 0;
        if (selected <= 0)
        {
            foreach (var enemy in enemies)
            {
                if (enemy != null && !enemy.IsDead)
                {
                    action(enemy);
                }
            }
        }
        else
        {
            int enemyIdx = selected - 1;
            if (enemyIdx >= 0 && enemyIdx < enemies.Count)
            {
                var target = enemies[enemyIdx];
                if (target != null && !target.IsDead)
                {
                    action(target);
                }
            }
        }
        RefreshRealTimeStatusTabs();
    }

}
