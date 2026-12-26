using System;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Newtonsoft.Json;
using Terraria;
using Terraria.GameContent;

namespace ItemCreatorMod
{
    /// <summary>
    /// Turns a pack into a small mod in tModLoader's Mod Sources folder. The player then builds and publishes it
    /// from Workshop > Develop Mods like any mod. It needs Item Creator, and Item Creator installs its pack for
    /// everyone who subscribes (see ModPacks).
    /// </summary>
    public static class PackPublisher
    {
        public static string ModSourcesFolder => Path.Combine(Program.SavePathShared, "ModSources");

        /// <summary>A mod's internal name from its display name: letters and digits only, starting with a letter.</summary>
        public static string InternalName(string displayName)
        {
            var sb = new StringBuilder();
            foreach (string word in (displayName ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string clean = new string(word.Where(c => c < 128 && char.IsLetterOrDigit(c)).ToArray());
                if (clean.Length > 0)
                    sb.Append(char.ToUpperInvariant(clean[0])).Append(clean.Substring(1));
            }
            string name = sb.ToString().TrimStart('0', '1', '2', '3', '4', '5', '6', '7', '8', '9');
            if (name.Length > 40) name = name.Substring(0, 40);
            return name;
        }

        public static string FolderFor(string internalName) => Path.Combine(ModSourcesFolder, internalName);

        /// <summary>True when the folder is one this tool made earlier (so it may be updated).</summary>
        public static bool IsOurs(string folder) => Directory.Exists(Path.Combine(folder, "ItemCreatorPacks"));

        /// <summary>The version in an existing build.txt, or null.</summary>
        public static Version ExistingVersion(string folder)
        {
            try
            {
                string build = Path.Combine(folder, "build.txt");
                if (!File.Exists(build)) return null;
                foreach (string line in File.ReadAllLines(build))
                {
                    string[] parts = line.Split('=', 2);
                    if (parts.Length == 2 && parts[0].Trim() == "version" && Version.TryParse(parts[1].Trim(), out Version v))
                        return v;
                }
            }
            catch { }
            return null;
        }

        public static bool Create(string packName, string displayName, string author, string versionText, string description, string iconPath, out string message)
        {
            displayName = (displayName ?? "").Trim();
            author = (author ?? "").Trim().Replace("\n", " ");
            description = (description ?? "").Trim();
            string internalName = InternalName(displayName);

            if (internalName.Length < 3)
            {
                message = "Give the mod a name with at least 3 letters.";
                return false;
            }
            if (internalName == "ItemCreatorMod" || internalName == "ModLoader" || internalName == "Terraria")
            {
                message = "That name is taken. Choose another.";
                return false;
            }
            if (!Version.TryParse(versionText?.Trim(), out Version version) || version.Major < 0)
            {
                message = "Version should look like 1.0 or 1.2.";
                return false;
            }

            PackFile file = PackStore.BuildFile(packName);
            if (file == null)
            {
                message = $"\"{packName}\" has no items to publish.";
                return false;
            }
            file.Author = author;
            file.Description = description;

            string folder = FolderFor(internalName);
            if (Directory.Exists(folder) && !IsOurs(folder))
            {
                message = $"Your Mod Sources already has a different mod called {internalName}. Choose another name.";
                return false;
            }

            try
            {
                Directory.CreateDirectory(folder);
                string packFolder = Path.Combine(folder, "ItemCreatorPacks");
                if (Directory.Exists(packFolder))
                    foreach (string old in Directory.GetFiles(packFolder, "*.json"))
                        File.Delete(old);   // a renamed pack shouldn't leave its old copy behind
                Directory.CreateDirectory(packFolder);
                File.WriteAllText(Path.Combine(packFolder, PackStore.FileNameFor(packName)), JsonConvert.SerializeObject(file));

                File.WriteAllText(Path.Combine(folder, "build.txt"),
                    $"displayName = {displayName.Replace("\n", " ")}\n" +
                    $"author = {(author.Length > 0 ? author : "Unknown")}\n" +
                    $"version = {version}\n" +
                    "modReferences = ItemCreatorMod\n");

                File.WriteAllText(Path.Combine(folder, "description.txt"),
                    (description.Length > 0 ? description + "\n\n" : "") +
                    $"An item pack made with Item Creator ({file.Items.Count} item(s)).\n" +
                    $"Needs the Item Creator mod. The items appear in the pack \"{packName}\" when the game loads: " +
                    "press K and use Manage packs to switch it on or off.");

                File.WriteAllText(Path.Combine(folder, internalName + ".cs"),
                    "using Terraria.ModLoader;\n\n" +
                    $"namespace {internalName}\n{{\n" +
                    "    // An item pack made with Item Creator. The items are in the ItemCreatorPacks folder;\n" +
                    "    // Item Creator installs them when the game loads. No code is needed here.\n" +
                    $"    public class {internalName} : Mod\n    {{\n    }}\n}}\n");

                File.WriteAllText(Path.Combine(folder, internalName + ".csproj"),
                    "<Project Sdk=\"Microsoft.NET.Sdk\">\n" +
                    "  <Import Project=\"..\\tModLoader.targets\" />\n" +
                    "  <PropertyGroup>\n" +
                    $"    <AssemblyName>{internalName}</AssemblyName>\n" +
                    "    <TargetFramework>net6.0</TargetFramework>\n" +
                    "    <PlatformTarget>AnyCPU</PlatformTarget>\n" +
                    "    <LangVersion>latest</LangVersion>\n" +
                    "  </PropertyGroup>\n" +
                    "</Project>\n");

                WriteIcon(Path.Combine(folder, "icon.png"), PackStore.SlotsIn(packName).FirstOrDefault(), iconPath);
            }
            catch (Exception e)
            {
                message = "Could not write the mod files: " + e.Message;
                return false;
            }

            message = $"Made the mod \"{displayName}\" ({internalName}) with {file.Items.Count} item(s).";
            return true;
        }

        public const int IconSize = 80;

        /// <summary>
        /// The 80x80 mod icon tModLoader needs: the chosen picture (any size, fitted in), or else the pack's first
        /// item, on a dark frame where the picture is see-through. Must run on the main thread.
        /// </summary>
        static void WriteIcon(string path, int slot, string iconPath)
        {
            if (Main.dedServ) return;
            Color[] pixels = MakeIcon(slot, iconPath);
            using var icon = new Texture2D(Main.graphics.GraphicsDevice, IconSize, IconSize);
            icon.SetData(pixels);
            using var fs = File.Create(path);
            icon.SaveAsPng(fs, IconSize, IconSize);
        }

        public static Color[] MakeIcon(int slot, string iconPath)
        {
            const int S = IconSize;
            var pixels = new Color[S * S];
            bool custom = !string.IsNullOrWhiteSpace(iconPath) && File.Exists(iconPath);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                    pixels[y * S + x] = !custom && (x < 3 || y < 3 || x >= S - 3 || y >= S - 3) ? new Color(63, 82, 151) : new Color(30, 40, 80);

            try
            {
                if (custom)
                {
                    using var fs = File.OpenRead(iconPath);
                    using Texture2D tex = Texture2D.FromStream(Main.graphics.GraphicsDevice, fs);
                    var src = new Color[tex.Width * tex.Height];
                    tex.GetData(src);
                    // A picture of any size fills the whole icon.
                    Draw(pixels, src, tex.Width, tex.Height, S, false);   // loaded from a file: plain (not premultiplied) colours
                }
                else
                {
                    int type = slot >= 0 && slot < ItemStore.MaxSlots ? ItemStore.Types[slot] : 0;
                    if (type > 0)
                    {
                        Main.instance.LoadItem(type);
                        Texture2D tex = TextureAssets.Item[type].Value;
                        Rectangle frame = Main.itemAnimations[type] != null ? Main.itemAnimations[type].GetFrame(tex) : tex.Bounds;
                        frame = Rectangle.Intersect(frame, tex.Bounds);
                        if (frame.Width > 0 && frame.Height > 0)
                        {
                            var src = new Color[frame.Width * frame.Height];
                            tex.GetData(0, frame, src, 0, src.Length);
                            Draw(pixels, src, frame.Width, frame.Height, 64, true);   // game textures are premultiplied
                        }
                    }
                }
            }
            catch (Exception e)
            {
                ItemCreatorMod.Instance?.Logger.Warn("Could not draw the mod icon picture: " + e.Message);
            }
            return pixels;
        }

        /// <summary>
        /// Draws a picture centred into the icon, fitted inside box x box. Small pixel art is enlarged by a whole
        /// number so it stays crisp; big pictures are shrunk by averaging so they stay smooth.
        /// </summary>
        static void Draw(Color[] icon, Color[] src, int w, int h, int box, bool premultiplied)
        {
            const int S = IconSize;
            float scale = Math.Min(box / (float)w, box / (float)h);
            if (scale >= 1f) scale = (float)Math.Floor(scale);
            int dw = Math.Max(1, (int)(w * scale)), dh = Math.Max(1, (int)(h * scale));
            int ox = (S - dw) / 2, oy = (S - dh) / 2;

            for (int y = 0; y < dh; y++)
            {
                int y0 = (int)(y / scale), y1 = Math.Min(h, Math.Max(y0 + 1, (int)((y + 1) / scale)));
                for (int x = 0; x < dw; x++)
                {
                    int x0 = (int)(x / scale), x1 = Math.Min(w, Math.Max(x0 + 1, (int)((x + 1) / scale)));
                    float r = 0, g = 0, b = 0, a = 0;
                    int n = 0;
                    for (int yy = Math.Min(y0, h - 1); yy < y1; yy++)
                        for (int xx = Math.Min(x0, w - 1); xx < x1; xx++)
                        {
                            Color c = src[yy * w + xx];
                            float k = premultiplied ? 1f : c.A / 255f;
                            r += c.R * k; g += c.G * k; b += c.B * k; a += c.A;
                            n++;
                        }
                    if (n == 0) continue;
                    int i = (oy + y) * S + ox + x;
                    float alpha = a / n / 255f;
                    if (alpha <= 0f) continue;
                    // With premultiplied colours, blending over the background is: colour + background * (1 - alpha).
                    Color bg = icon[i];
                    icon[i] = new Color(
                        (int)Math.Min(255, r / n + bg.R * (1 - alpha)),
                        (int)Math.Min(255, g / n + bg.G * (1 - alpha)),
                        (int)Math.Min(255, b / n + bg.B * (1 - alpha)), 255);
                }
            }
        }
    }
}
