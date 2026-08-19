using System.Xml.Linq;
using StormworksServerManager.Core.Models;

namespace StormworksServerManager.Core.Config;

/// <summary>
/// Typed, round-trip-safe wrapper around a Stormworks server_config.xml file.
/// Unknown attributes/elements created by newer game versions are preserved on save,
/// since we mutate the loaded XDocument in place instead of rebuilding it from a POCO.
/// </summary>
public sealed class ServerConfigDocument
{
    private readonly XDocument _doc;
    private readonly XElement _root;

    public string? SourcePath { get; private set; }

    private ServerConfigDocument(XDocument doc, string? sourcePath)
    {
        _doc = doc;
        _root = doc.Root ?? throw new InvalidOperationException("server_config.xml has no root element.");
        SourcePath = sourcePath;
    }

    public static ServerConfigDocument Load(string path)
    {
        var doc = XDocument.Load(path, LoadOptions.PreserveWhitespace);
        return new ServerConfigDocument(doc, path);
    }

    public static ServerConfigDocument CreateDefault()
    {
        var doc = XDocument.Parse(
            """
            <server_data
                port="25564"
                name="Stormworks Server"
                seed=""
                save_name=""
                max_players="32"
                password=""
                day_length="30"
                night_length="30"
                base_island=""
                despawn_on_leave="false"
                physics_timestep="0"
                wildlife_enabled="true"
                starting_currency="20000"
                third_person="true"
                third_person_vehicle="true"
                vehicle_damage="false"
                player_damage="false"
                npc_damage="false"
                aggressive_animals="false"
                sea_monsters="false"
                teleport_vehicle="true"
                fast_travel="true"
                infinite_resources="false"
                infinite_fuel="false"
                infinite_ammo="false"
                infinite_batteries="false"
                unlock_all_islands="false"
                unlock_components="true"
                component_mods="true">
                <admins />
                <authorized />
                <whitelist />
                <blacklist />
                <playlists />
                <mods />
            </server_data>
            """);
        return new ServerConfigDocument(doc, null);
    }

    public void Save(string path)
    {
        _doc.Save(path, SaveOptions.None);
        SourcePath = path;
    }

    public string ToXmlString() => _doc.ToString(SaveOptions.None);

    // --- Known scalar attributes -------------------------------------------------

    public string GetAttribute(string name) => _root.Attribute(name)?.Value ?? string.Empty;

    public void SetAttribute(string name, string value) => _root.SetAttributeValue(name, value);

    public int GetIntAttribute(string name, int fallback = 0) =>
        int.TryParse(_root.Attribute(name)?.Value, out var v) ? v : fallback;

    public void SetIntAttribute(string name, int value) => _root.SetAttributeValue(name, value);

    public bool GetBoolAttribute(string name, bool fallback = false) =>
        bool.TryParse(_root.Attribute(name)?.Value, out var v) ? v : fallback;

    public void SetBoolAttribute(string name, bool value) =>
        _root.SetAttributeValue(name, value ? "true" : "false");

    // Convenience shortcuts for the fields the manager UI edits directly. Names/defaults are
    // taken from an actual game-generated server_config.xml (Stormworks v1.12.x), not guessed
    // from third-party guides - those disagreed with each other and with the real file on
    // several names (e.g. there is no single "day_night_length"; it's split day_length/night_length,
    // and there is no "lan_only" attribute at all).
    public string ServerName { get => GetAttribute("name"); set => SetAttribute("name", value); }
    public int Port { get => GetIntAttribute("port", 25564); set => SetIntAttribute("port", value); }
    public string SaveName { get => GetAttribute("save_name"); set => SetAttribute("save_name", value); }
    public int MaxPlayers { get => GetIntAttribute("max_players", 32); set => SetIntAttribute("max_players", value); }
    public string Password { get => GetAttribute("password"); set => SetAttribute("password", value); }
    public string Seed { get => GetAttribute("seed"); set => SetAttribute("seed", value); }
    public int DayLengthMinutes { get => GetIntAttribute("day_length", 30); set => SetIntAttribute("day_length", value); }
    public int NightLengthMinutes { get => GetIntAttribute("night_length", 30); set => SetIntAttribute("night_length", value); }
    public bool DespawnOnLeave { get => GetBoolAttribute("despawn_on_leave", false); set => SetBoolAttribute("despawn_on_leave", value); }
    public int PhysicsTimestep { get => GetIntAttribute("physics_timestep", 0); set => SetIntAttribute("physics_timestep", value); }
    public string BaseIsland { get => GetAttribute("base_island"); set => SetAttribute("base_island", value); }
    public bool WildlifeEnabled { get => GetBoolAttribute("wildlife_enabled", true); set => SetBoolAttribute("wildlife_enabled", value); }
    public int StartingCurrency { get => GetIntAttribute("starting_currency", 20000); set => SetIntAttribute("starting_currency", value); }

    /// <summary>
    /// Every attribute on the root element as (name, value) pairs, in file order. Used to drive
    /// a generic "everything else" editor for the ~40 gameplay/cheat toggles server_config.xml
    /// carries (third_person, vehicle_damage, infinite_ammo, dlc_*, ...) without hand-declaring
    /// a property per attribute - and it stays correct if the game adds or removes one.
    /// </summary>
    public IReadOnlyList<(string Name, string Value)> GetAllAttributes() =>
        _root.Attributes().Select(a => (a.Name.LocalName, a.Value)).ToList();

    // --- List sections: <admins><id value="..."/></admins>, etc. -----------------

    public List<IdListEntry> GetIdList(string sectionName) =>
        GetOrCreateSection(sectionName)
            .Elements("id")
            .Select(e => new IdListEntry(e.Attribute("value")?.Value ?? string.Empty))
            .Where(e => !string.IsNullOrWhiteSpace(e.SteamId))
            .ToList();

    public void SetIdList(string sectionName, IEnumerable<IdListEntry> entries)
    {
        var section = GetOrCreateSection(sectionName);
        section.RemoveNodes();
        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.SteamId)) continue;
            section.Add(new XElement("id", new XAttribute("value", entry.SteamId)));
        }
    }

    public List<ModPathEntry> GetPathList(string sectionName) =>
        GetOrCreateSection(sectionName)
            .Elements("path")
            .Select(e => new ModPathEntry(e.Attribute("path")?.Value ?? string.Empty))
            .Where(e => !string.IsNullOrWhiteSpace(e.Path))
            .ToList();

    public void SetPathList(string sectionName, IEnumerable<ModPathEntry> entries)
    {
        var section = GetOrCreateSection(sectionName);
        section.RemoveNodes();
        foreach (var entry in entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Path)) continue;
            section.Add(new XElement("path", new XAttribute("path", entry.Path)));
        }
    }

    private XElement GetOrCreateSection(string name)
    {
        var section = _root.Element(name);
        if (section is null)
        {
            section = new XElement(name);
            _root.Add(section);
        }
        return section;
    }
}
