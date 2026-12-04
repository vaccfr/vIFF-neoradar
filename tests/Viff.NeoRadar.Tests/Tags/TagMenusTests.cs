using System;
using System.Collections.Generic;
using System.Linq;
using NeoRadar.PluginSdk.Tag;
using Viff.NeoRadar.Cdm;
using Viff.NeoRadar.Common;
using Viff.NeoRadar.Tags;
using Viff.NeoRadar.Tests.Fakes;
using Viff.NeoRadar.Viff;
using Xunit;

namespace Viff.NeoRadar.Tests.Tags;

public sealed class TagMenusTests
{
    private const string Prefix = "plugin:vIFF CDM:ACTION_";

    private readonly FakeTags _tags = new();
    private readonly CdmStore _store = new();
    private readonly TagMenus _menus;

    public TagMenusTests()
    {
        FakeViffApi api = new();
        ManualClock clock = new(TestData.Noon);
        JobScheduler scheduler = new(clock, new FakeLogger());
        FlightActions actions = new(api, _store, new ConnectionGate(FakeFsd.LiveAtc("LFPG_DEL")), scheduler,
            new Notifier(new FakeChat(), new FakeFeedback()), clock, () => { });
        _menus = new TagMenus(_tags, _store, new AirportControls(new FakeSettings()), actions, new FakeLogger());
        _store.SetCapacity("LFPG", new AirportCapacity("LFPG", 30, 12, true), TestData.Noon);
        _store.ReplaceDepartures("LFPG", new List<DepartureRecord> { TestData.Departure("AFR1", "1210") }, TestData.Noon);
    }

    [Theory]
    [InlineData("TOBT Menu")]
    [InlineData("TTOT Menu")]
    [InlineData("CTOT Menu")]
    [InlineData("ETFMS Menu")]
    [InlineData("DEICE Menu")]
    [InlineData("TSAC Menu")]
    [InlineData("CTOC Menu")]
    [InlineData("CDM Menu")]
    public void Register_GivesEveryMenuADropdown_SoTheClientAsksForItOnAClick(string menu)
    {
        _menus.Register();

        Assert.True(_tags.Dropdowns.ContainsKey(Prefix + menu));
    }

    [Fact]
    public void Register_GivesNoDropdownToAnActionThatRunsOnAClick()
    {
        _menus.Register();

        Assert.False(_tags.Dropdowns.ContainsKey(Prefix + "RDY"));
        Assert.False(_tags.Dropdowns.ContainsKey(Prefix + "TOBT Edit"));
    }

    [Fact]
    public void TobtMenuClick_OnAListedFlight_FillsTheMenuWithReadyAndEdit()
    {
        _menus.Register();

        bool shown = _menus.OnTagShowDropdown(new TagShowDropdownEvent { ActionId = Prefix + "TOBT Menu", Callsign = "AFR1", PlanCallsign = "AFR1" });

        Assert.True(shown);
        DropdownDefinition menu = _tags.Dropdowns[Prefix + "TOBT Menu"];
        Assert.Equal(new[] { "ready-tobt", "edit-tobt" }, menu.Components.Select(c => c.Id).ToArray());
    }

    [Fact]
    public void TobtMenu_IsSizedToItsLongestLine_NotAFixedWidth()
    {
        _menus.Register();
        _menus.OnTagShowDropdown(new TagShowDropdownEvent { ActionId = Prefix + "TOBT Menu", Callsign = "AFR1", PlanCallsign = "AFR1" });

        // "Edit TOBT (HHMM)": 16 characters at 7 px, plus padding.
        Assert.Equal(16 * 7 + 32, _tags.Dropdowns[Prefix + "TOBT Menu"].Width);
    }

    private sealed class FakeTags : ITagInterface
    {
        private readonly HashSet<string> _actions = new(StringComparer.Ordinal);

        public Dictionary<string, DropdownDefinition> Dropdowns { get; } = new(StringComparer.Ordinal);

        public string RegisterTagItem(TagItemDefinition definition) => "plugin:vIFF CDM:TAG_" + definition.Name;

        public string RegisterTagAction(TagActionDefinition definition)
        {
            string id = Prefix + definition.Name;
            _actions.Add(id);
            return id;
        }

        public bool UpdateTagValue(string tagId, string value, TagContext context) => true;

        public bool SetActionDropdown(string actionId, DropdownDefinition dropdown) =>
            _actions.Contains(actionId) && Dropdowns.TryAdd(actionId, dropdown);

        public bool UpdateActionDropdown(string actionId, DropdownDefinition dropdown)
        {
            if (!_actions.Contains(actionId)) return false;
            Dropdowns[actionId] = dropdown;
            return true;
        }

        public bool RemoveActionDropdown(string actionId) => Dropdowns.Remove(actionId);

        public DropdownDefinition? GetDropdownForAction(string actionId) => Dropdowns.GetValueOrDefault(actionId);
    }
}
