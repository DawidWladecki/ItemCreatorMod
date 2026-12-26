using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Terraria.ModLoader;

namespace ItemCreatorMod
{
    /// <summary>
    /// Installs item packs that other mods carry (preset mods made with "Publish as a mod"). Any enabled mod with
    /// files in an ItemCreatorPacks folder is checked at startup: new packs are added, and a pack is updated when its
    /// mod's version changes. A pack the player deleted stays deleted.
    /// </summary>
    public static class ModPacks
    {
        public const string Folder = "ItemCreatorPacks/";
        const int MaxPackBytes = 64 * 1024 * 1024;

        static string RecordFile => Path.Combine(ItemStore.Folder, "modpacks.json");

        /// <summary>Packs found in enabled mods this session, for the packs window: (mod display name, pack name, installed?).</summary>
        public static readonly List<(string Mod, string Pack, bool Installed)> Found = new List<(string, string, bool)>();

        public static void InstallFromMods()
        {
            Found.Clear();
            Dictionary<string, string> record = LoadRecord();
            bool changed = false;

            foreach (Mod mod in ModLoader.Mods)
            {
                if (mod == null || mod is ItemCreatorMod || mod.Name == "ModLoader")
                    continue;

                List<string> files;
                try { files = mod.GetFileNames(); }
                catch { continue; }
                if (files == null)
                    continue;

                foreach (string file in files.Where(f => f.StartsWith(Folder, StringComparison.OrdinalIgnoreCase)
                                                        && f.EndsWith(".json", StringComparison.OrdinalIgnoreCase)))
                {
                    string key = mod.Name + "/" + file.Substring(Folder.Length);
                    string version = mod.Version.ToString();
                    PackInfo existing = PackStore.Packs.Find(p => string.Equals(p.Source, key, StringComparison.OrdinalIgnoreCase));

                    bool known = record.TryGetValue(key, out string installedVersion);
                    if (existing == null && known)
                    {
                        // Installed before and then deleted by the player: leave it alone.
                        Found.Add((mod.DisplayName, key, false));
                        continue;
                    }
                    if (existing != null && installedVersion == version)
                    {
                        Found.Add((mod.DisplayName, existing.Name, true));
                        continue;
                    }

                    try
                    {
                        byte[] bytes = mod.GetFileBytes(file);
                        if (bytes == null || bytes.Length > MaxPackBytes)
                            continue;
                        var pack = JsonConvert.DeserializeObject<PackFile>(Encoding.UTF8.GetString(bytes));
                        string name = PackStore.ImportFile(pack, mod.DisplayName, out string message, key, existing?.Name, quiet: true);
                        ItemCreatorMod.Instance?.Logger.Info($"Pack from {mod.Name} ({file}): {message}");
                        if (name == null)
                            continue;
                        record[key] = version;
                        changed = true;
                        Found.Add((mod.DisplayName, name, true));
                    }
                    catch (Exception e)
                    {
                        ItemCreatorMod.Instance?.Logger.Warn($"Could not install the pack {file} from {mod.Name}: {e.Message}");
                    }
                }
            }

            if (changed)
                SaveRecord(record);
        }

        static Dictionary<string, string> LoadRecord()
        {
            try
            {
                if (File.Exists(RecordFile))
                    return JsonConvert.DeserializeObject<Dictionary<string, string>>(File.ReadAllText(RecordFile))
                        ?? new Dictionary<string, string>();
            }
            catch (Exception e)
            {
                ItemCreatorMod.Instance?.Logger.Warn("Could not read modpacks.json: " + e.Message);
            }
            return new Dictionary<string, string>();
        }

        static void SaveRecord(Dictionary<string, string> record)
        {
            try
            {
                Directory.CreateDirectory(ItemStore.Folder);
                File.WriteAllText(RecordFile, JsonConvert.SerializeObject(record, Formatting.Indented));
            }
            catch (Exception e)
            {
                ItemCreatorMod.Instance?.Logger.Warn("Could not save modpacks.json: " + e.Message);
            }
        }
    }
}
