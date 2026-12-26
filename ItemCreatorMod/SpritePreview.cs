using System;
using System.IO;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.GameContent;
using Terraria.GameContent.UI.Elements;
using Terraria.UI;

namespace ItemCreatorMod
{
    /// <summary>Shows the sprite the item will use: the custom PNG if one is set, otherwise the chosen vanilla sprite.</summary>
    public class SpritePreview : UIPanel
    {
        readonly Func<int> getItemId;
        readonly Func<string> getCustomPath;

        string cachedPath;
        DateTime cachedTime;
        Texture2D cachedTex;

        public SpritePreview(Func<int> getItemId, Func<string> getCustomPath)
        {
            this.getItemId = getItemId;
            this.getCustomPath = getCustomPath;
            SetPadding(4);
            BackgroundColor = new Color(20, 28, 60) * 0.9f;
        }

        void ClearCache()
        {
            cachedTex?.Dispose();
            cachedTex = null;
            cachedPath = null;
        }

        Texture2D GetCustomTexture()
        {
            string path = getCustomPath?.Invoke()?.Trim();
            if (string.IsNullOrEmpty(path))
            {
                ClearCache();
                return null;
            }

            // Re-check the file only once a second.
            if (path == cachedPath && Main.GameUpdateCount % 60 != 0)
                return cachedTex;

            if (!File.Exists(path))
            {
                ClearCache();
                cachedPath = path;
                return null;
            }

            DateTime written = File.GetLastWriteTimeUtc(path);
            if (path == cachedPath && written == cachedTime)
                return cachedTex;

            ClearCache();
            cachedPath = path;
            cachedTime = written;
            try
            {
                using (var fs = File.OpenRead(path))
                    cachedTex = Texture2D.FromStream(Main.graphics.GraphicsDevice, fs);
            }
            catch
            {
                cachedTex = null;
            }
            return cachedTex;
        }

        protected override void DrawSelf(SpriteBatch spriteBatch)
        {
            base.DrawSelf(spriteBatch);

            Texture2D tex = GetCustomTexture();
            if (tex == null)
            {
                int id = getItemId();
                Main.instance.LoadItem(id);
                tex = TextureAssets.Item[id].Value;
            }

            CalculatedStyle dims = GetInnerDimensions();
            float scale = Math.Min(3f, Math.Min(dims.Width / tex.Width, dims.Height / tex.Height));
            spriteBatch.Draw(tex, dims.Center(), null, Color.White, 0f, tex.Size() / 2f, scale, SpriteEffects.None, 0f);
        }
    }
}
