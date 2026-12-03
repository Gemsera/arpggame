using System.Collections.Generic;
using Game.Core.Characters;
using Game.Core.Crafting;
using Game.Core.Data;
using Game.Core.Items;
using Game.Core.Loot;
using Game.Core.Stats;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Unity.Dev
{
    /// <summary>
    /// Dev character sheet: roll loot, equip it, craft it, and watch the compiled stats and each slot's
    /// status. A view only: every rule lives in Game.Core (<see cref="Character"/>, <see cref="LootGenerator"/>,
    /// <see cref="OrbCrafting"/>); this sends requests and shows the results. Redraws only when
    /// <see cref="Character.Version"/> changes or the view's own state (loot, selection) does.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class CharacterSheetController : MonoBehaviour
    {
        // Debug attributes go under a buff source the game will never hand out.
        private static readonly StatSource DebugAttributesSource = new StatSource(StatSourceKind.Buff, 9000);
        private static readonly string[] AttributeIds = { "strength", "dexterity", "intelligence" };
        private const float DebugAttributeAmount = 100f;

        private static readonly Orb[] Orbs = { Orb.Strip, Orb.Polish, Orb.Reroll, Orb.Temper };

        [SerializeField] private string startingClass = "witch";
        [SerializeField, Min(1)] private int startingLevel = 1;

        private GameData _data;
        private Character _character;
        private readonly List<Item> _loot = new List<Item>();
        private Item _selected;
        private int _shownVersion = -1;
        private bool _viewDirty = true;

        // UI
        private VisualElement _errorPanel, _sheet;
        private Label _errorText, _status;
        private DropdownField _class, _monsterRarity;
        private IntegerField _level, _itemLevel, _lootSeed, _craftSeed;
        private Toggle _debugAttributes, _hideZeros;
        private ScrollView _slots, _stats, _lootList, _details;
        private Button _equip, _unequip, _identify;
        private readonly Dictionary<Orb, Button> _orbButtons = new Dictionary<Orb, Button>();

        // --- lifecycle ---

        private void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            if (root == null || root.Q("sheet") == null)
            {
                Debug.LogError("CharacterSheetController: the UIDocument needs CharacterSheet.uxml as its Source Asset.", this);
                enabled = false;
                return;
            }
            BindUi(root);
            GameDataProvider.Reloaded += OnDataReloaded;
            Load(GameDataProvider.Current, "Ready. Roll some loot.");
        }

        private void OnDisable()
        {
            GameDataProvider.Reloaded -= OnDataReloaded;
        }

        private void Update()
        {
            if (_character == null)
                return;
            if (_viewDirty || _character.Version != _shownVersion)
                Redraw();
        }

        private void OnDataReloaded(GameDataLoadResult result)
            => Load(result, "Data reloaded. Gear and loot were cleared: they belonged to the old data.");

        // --- loading ---

        private void Load(GameDataLoadResult result, string message)
        {
            _loot.Clear();
            _selected = null;
            _character = null;
            _data = null;

            if (!result.Succeeded)
            {
                ShowErrors(result.Errors);
                return;
            }
            if (result.Data.CharacterClasses.Count == 0)
            {
                ShowErrors(new[] { "The data has no character classes (data/character_classes)." });
                return;
            }

            _data = result.Data;
            _errorPanel.style.display = DisplayStyle.None;
            _sheet.style.display = DisplayStyle.Flex;

            var classIds = new List<string>();
            foreach (CharacterClassDefinition c in _data.CharacterClasses.All)
                classIds.Add(c.Id);
            string classId = classIds.Contains(startingClass) ? startingClass : classIds[0];
            _class.choices = classIds;
            _class.SetValueWithoutNotify(classId);

            int level = Mathf.Max(1, _level.value > 0 ? _level.value : startingLevel);
            _level.SetValueWithoutNotify(level);
            _character = new Character(_data, classId, level);
            ApplyDebugAttributes();

            SetStatus(message);
            _viewDirty = true;
        }

        private void ShowErrors(IReadOnlyList<string> errors)
        {
            _sheet.style.display = DisplayStyle.None;
            _errorPanel.style.display = DisplayStyle.Flex;
            _errorText.text = string.Join("\n", errors);
        }

        // --- binding ---

        private void BindUi(VisualElement root)
        {
            _errorPanel = root.Q("error-panel");
            _sheet = root.Q("sheet");
            _errorText = root.Q<Label>("error-text");
            _status = root.Q<Label>("status");

            _class = root.Q<DropdownField>("class");
            _level = root.Q<IntegerField>("level");
            _level.SetValueWithoutNotify(startingLevel);
            _debugAttributes = root.Q<Toggle>("debug-attributes");
            _hideZeros = root.Q<Toggle>("hide-zeros");

            _slots = root.Q<ScrollView>("slots");
            _stats = root.Q<ScrollView>("stats");
            _lootList = root.Q<ScrollView>("loot");
            _details = root.Q<ScrollView>("details");

            _itemLevel = root.Q<IntegerField>("item-level");
            _lootSeed = root.Q<IntegerField>("loot-seed");
            _craftSeed = root.Q<IntegerField>("craft-seed");
            _monsterRarity = root.Q<DropdownField>("monster-rarity");
            _monsterRarity.choices = new List<string>(System.Enum.GetNames(typeof(MonsterRarity)));
            _monsterRarity.SetValueWithoutNotify(MonsterRarity.Rare.ToString());

            _equip = root.Q<Button>("equip");
            _unequip = root.Q<Button>("unequip");
            _identify = root.Q<Button>("identify");
            foreach (Orb orb in Orbs)
                _orbButtons[orb] = root.Q<Button>("orb-" + orb.ToString().ToLowerInvariant());

            _class.RegisterValueChangedCallback(e => ChangeClass(e.newValue));
            _level.RegisterValueChangedCallback(e => ChangeLevel(e.newValue));
            _debugAttributes.RegisterValueChangedCallback(_ => ApplyDebugAttributes());
            _hideZeros.RegisterValueChangedCallback(_ => _viewDirty = true);
            root.Q<Button>("reload").clicked += () => GameDataProvider.Reload();
            root.Q<Button>("error-reload").clicked += () => GameDataProvider.Reload();
            root.Q<Button>("roll").clicked += RollLoot;
            _equip.clicked += EquipSelected;
            _unequip.clicked += UnequipSelected;
            _identify.clicked += IdentifySelected;
            foreach (Orb orb in Orbs)
            {
                Orb o = orb;
                _orbButtons[orb].clicked += () => UseOrb(o);
            }
        }

        // --- requests ---

        private void ChangeClass(string classId)
        {
            if (_character == null || classId == _character.ClassId)
                return;

            // Move the gear over through normal equips, so the new class's requirements apply.
            var gear = new List<(SlotRef, Item)>();
            foreach (SlotStatus s in _character.Slots)
            {
                if (s.Item != null)
                    gear.Add((s.Slot, s.Item));
            }

            _character = new Character(_data, classId, _character.Level);
            ApplyDebugAttributes();

            int refused = 0;
            foreach ((SlotRef slot, Item item) in gear)
            {
                EquipResult r = _character.Equip(slot, item);
                if (!r.Succeeded)
                {
                    _loot.Add(item);
                    refused++;
                }
                foreach (DisplacedItem d in r.Displaced)
                    _loot.Add(d.Item);
            }

            SetStatus(refused == 0
                ? $"Now a {classId}."
                : $"Now a {classId}. {refused} item(s) couldn't be equipped and went back to the loot list.");
            _viewDirty = true;
        }

        private void ChangeLevel(int level)
        {
            if (_character == null)
                return;
            level = Mathf.Max(1, level);
            _level.SetValueWithoutNotify(level);
            _character.SetLevel(level);
        }

        private void ApplyDebugAttributes()
        {
            if (_character == null)
                return;
            if (!_debugAttributes.value)
            {
                _character.RemoveStatSource(DebugAttributesSource);
                return;
            }

            var grants = new List<StatGrant>();
            foreach (string id in AttributeIds)
            {
                if (_data.Stats.TryGetIndex(id, out int index))
                    grants.Add(StatGrant.Plain(index, DebugAttributeAmount));
            }
            _character.SetStatSource(DebugAttributesSource, grants);
        }

        private void RollLoot()
        {
            if (_data == null)
                return;
            int itemLevel = Mathf.Max(1, _itemLevel.value);
            int seed = Mathf.Max(0, _lootSeed.value);
            var rarity = (MonsterRarity)System.Enum.Parse(typeof(MonsterRarity), _monsterRarity.value);

            IReadOnlyList<Item> items = LootGenerator.Roll(new LootRequest(itemLevel, rarity, (ulong)seed), _data);
            _loot.AddRange(items);

            // Next seed, so rolling again gives new loot while every roll stays reproducible.
            _lootSeed.SetValueWithoutNotify(seed + 1);
            SetStatus($"Rolled {items.Count} item(s): item level {itemLevel}, {rarity} monster, seed {seed}.");
            _viewDirty = true;
        }

        private void EquipSelected()
        {
            Item item = _selected;
            if (item == null || !_loot.Contains(item))
                return;

            SlotRef? slot = PickSlot(item);
            if (slot == null)
            {
                SetStatus($"No slot accepts {_data.ItemClasses[item.Base.ClassIndex].Id}.");
                return;
            }

            EquipResult r = _character.Equip(slot.Value, item);
            if (!r.Succeeded)
            {
                SetStatus(r.Failure == EquipFailure.RequirementsNotMet
                    ? $"Can't equip {item.Base.Id}: {UnmetText(r.Unmet)}."
                    : $"Can't equip {item.Base.Id}: {r.Failure}.");
                return;
            }

            _loot.Remove(item);
            var back = new List<string>();
            foreach (DisplacedItem d in r.Displaced)
            {
                _loot.Add(d.Item);
                back.Add(d.Item.Base.Id);
            }
            SetStatus(back.Count == 0
                ? $"Equipped {item.Base.Id} in {_data.Containers.Describe(slot.Value)}."
                : $"Equipped {item.Base.Id} in {_data.Containers.Describe(slot.Value)}; back to loot: {string.Join(", ", back)}.");
            _viewDirty = true;
        }

        /// <summary>
        /// The slot an equip goes to: the first empty, unblocked slot that accepts the item, else the first
        /// slot that accepts it (its item is replaced). A dev-scene convenience, not a game rule.
        /// </summary>
        private SlotRef? PickSlot(Item item)
        {
            SlotRef? firstAccepting = null;
            foreach (SlotStatus s in _character.Slots)
            {
                if (!s.Definition.Accepts(item.Base.ClassIndex))
                    continue;
                if (s.IsEmpty && s.BlockedBy == null)
                    return s.Slot;
                firstAccepting ??= s.Slot;
            }
            return firstAccepting;
        }

        private void UnequipSelected()
        {
            if (!TryFindEquipped(_selected, out SlotStatus status))
                return;
            Item item = _character.Unequip(status.Slot);
            _loot.Add(item);
            SetStatus($"Unequipped {item.Base.Id} from {_data.Containers.Describe(status.Slot)}.");
            _viewDirty = true;
        }

        private void IdentifySelected()
        {
            if (_selected == null || _selected.IsIdentified)
                return;
            _selected.Identify();
            SetStatus($"Identified {_selected.Base.Id}.");
            _viewDirty = true;
        }

        private void UseOrb(Orb orb)
        {
            Item item = _selected;
            if (item == null)
                return;
            if (!OrbCrafting.CanApply(item, orb, _data.Mods, _data.OrbSettings, null, out string reason))
            {
                SetStatus($"{orb}: {reason}");
                return;
            }

            int seed = Mathf.Max(0, _craftSeed.value);
            CraftResult result = OrbCrafting.Apply(item, orb, _data.Mods, _data.OrbSettings, new GameRandom((ulong)seed));
            _craftSeed.SetValueWithoutNotify(seed + 1);

            string what = result.NewMod == null
                ? $"removed {_data.Mods[result.OldMod.ModIndex].Id}"
                : ItemText.Mod(result.NewMod, _data.Mods);
            string lost = result.LostUncraftableMod ? " A mod crafting can't roll was lost for good." : "";
            SetStatus($"{orb} on {item.Base.Id} (craft seed {seed}): {result.Outcome}, {what}.{lost}");
            // An equipped item's change reaches the character through Item.Revision; the view redraws on Version.
            _viewDirty = true;
        }

        // --- drawing ---

        private void Redraw()
        {
            _shownVersion = _character.Version;
            _viewDirty = false;

            if (_selected != null && !_loot.Contains(_selected) && !TryFindEquipped(_selected, out _))
                _selected = null;

            DrawSlots();
            DrawStats();
            DrawLoot();
            DrawDetails();
        }

        private void DrawSlots()
        {
            _slots.Clear();
            ContainerDefinition shownContainer = null;
            foreach (SlotStatus s in _character.Slots)
            {
                if (s.Container != shownContainer)
                {
                    shownContainer = s.Container;
                    _slots.Add(Heading(s.Container.Id));
                }

                string content = s.BlockedBy != null ? $"blocked by {_data.Containers.Describe(s.BlockedBy.Value)}"
                               : s.IsEmpty ? "empty"
                               : ItemText.Title(s.Item);
                Item item = s.Item;
                var row = new Button(() => Select(item)) { text = $"{s.Definition.Id}: {content}" };
                row.AddToClassList("row-button");
                if (s.IsEmpty)
                    row.AddToClassList("slot--empty");
                else if (!s.IsActive)
                    row.AddToClassList("slot--inactive");
                if (item != null && item == _selected)
                    row.AddToClassList("row-button--selected");
                _slots.Add(row);

                if (!s.IsEmpty && !s.IsActive)
                {
                    foreach (UnmetRequirement u in s.Unmet)
                        _slots.Add(Line(ItemText.Unmet(u), "unmet"));
                }
            }
        }

        private void DrawStats()
        {
            _stats.Clear();
            CompiledStats compiled = _character.Stats;
            StatStage? shownStage = null;
            foreach (StatDefinition def in _data.Stats.All)
            {
                if (def.IsLocal)
                    continue; // item values, not character stats
                if (_hideZeros.value && StatText.IsZero(compiled, def.Index))
                    continue;
                if (def.Stage != shownStage)
                {
                    shownStage = def.Stage;
                    _stats.Add(Heading(def.Stage.ToString()));
                }
                _stats.Add(Line(StatText.Line(compiled, def.Index), "stat"));
            }
        }

        private void DrawLoot()
        {
            _lootList.Clear();
            if (_loot.Count == 0)
                _lootList.Add(Line("No loot. Press Roll loot.", "hint"));
            foreach (Item item in _loot)
            {
                Item it = item;
                var row = new Button(() => Select(it)) { text = ItemText.Title(item) };
                row.AddToClassList("row-button");
                row.AddToClassList("rarity--" + item.Rarity.ToString().ToLowerInvariant());
                if (item == _selected)
                    row.AddToClassList("row-button--selected");
                _lootList.Add(row);
            }
        }

        private void DrawDetails()
        {
            _details.Clear();
            Item item = _selected;
            bool equipped = TryFindEquipped(item, out SlotStatus status);
            bool inLoot = item != null && _loot.Contains(item);

            _equip.SetEnabled(inLoot);
            _unequip.SetEnabled(equipped);
            _identify.SetEnabled(item != null && !item.IsIdentified);

            if (item == null)
            {
                _details.Add(Line("Select an item in the loot list or a slot.", "hint"));
                foreach (Button b in _orbButtons.Values)
                {
                    b.SetEnabled(false);
                    b.tooltip = "";
                }
                return;
            }

            if (equipped)
                _details.Add(Line($"equipped in {_data.Containers.Describe(status.Slot)}" + (status.IsActive ? "" : " (inactive)"), "hint"));
            foreach (string line in ItemText.Lines(item, _data.Mods))
                _details.Add(Line(line, "detail"));
            if (equipped && !status.IsActive)
            {
                foreach (UnmetRequirement u in status.Unmet)
                    _details.Add(Line(ItemText.Unmet(u), "unmet"));
            }

            foreach (Orb orb in Orbs)
            {
                bool can = OrbCrafting.CanApply(item, orb, _data.Mods, _data.OrbSettings, null, out string reason);
                _orbButtons[orb].SetEnabled(can);
                _orbButtons[orb].tooltip = can ? "" : reason;
            }
        }

        // --- helpers ---

        private void Select(Item item)
        {
            if (item == null)
                return;
            _selected = item;
            _viewDirty = true;
        }

        private bool TryFindEquipped(Item item, out SlotStatus status)
        {
            if (item != null && _character != null)
            {
                foreach (SlotStatus s in _character.Slots)
                {
                    if (s.Item == item)
                    {
                        status = s;
                        return true;
                    }
                }
            }
            status = null;
            return false;
        }

        private static string UnmetText(IReadOnlyList<UnmetRequirement> unmet)
        {
            var parts = new List<string>(unmet.Count);
            foreach (UnmetRequirement u in unmet)
                parts.Add(ItemText.Unmet(u));
            return string.Join("; ", parts);
        }

        private void SetStatus(string text) => _status.text = text;

        private static Label Heading(string text)
        {
            var label = new Label(text);
            label.AddToClassList("heading");
            return label;
        }

        private static Label Line(string text, string cssClass)
        {
            var label = new Label(text);
            label.AddToClassList(cssClass);
            return label;
        }
    }
}
