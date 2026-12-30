using System;
using System.Globalization;
using TMPro;
using UnityEngine;

namespace TowerTrials
{
    public enum GameTextRole { Body, Display, Action, Number }

    public static class GameUiTheme
    {
        public static readonly Color Brass = new Color32(196, 163, 103, 255);
        public static readonly Color Parchment = new Color32(240, 232, 208, 255);
        public static readonly Color CrownGold = new Color32(255, 211, 116, 255);
        public static readonly Color[] ChapterColors =
        {
            new Color32(146, 222, 181, 255), new Color32(255, 166, 122, 255),
            new Color32(166, 215, 255, 255), new Color32(100, 225, 218, 255)
        };

        public static GameUiShape Crown(Transform parent, Vector2 anchor, Vector2 offset, float size)
        {
            var rect = GameUi.Rect("Crown", parent, anchor, anchor);
            rect.sizeDelta = Vector2.one * size;
            rect.anchoredPosition = offset;
            var crown = rect.gameObject.AddComponent<GameUiShape>();
            crown.Configure(GameUiShape.Shape.Crown, CrownGold);
            crown.raycastTarget = false;
            return crown;
        }

        private static TMP_FontAsset display, body, bold;
        public static string Number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);
        public static float PowerBadgeWidth(long value) => Mathf.Clamp(24 + Number(value).Length * 22, 136, 320);

        public static TMP_FontAsset Font(GameTextRole role)
        {
            if (display == null) display = Load("TT_Display");
            if (body == null) body = Load("TT_Body");
            if (bold == null) bold = Load("TT_Bold");
            return role == GameTextRole.Display ? display :
                role == GameTextRole.Action || role == GameTextRole.Number ? bold : body;
        }

        private static TMP_FontAsset Load(string name)
        {
            TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts/" + name);
            if (font == null) throw new InvalidOperationException("Missing game font: " + name + ". Run Tower Trials > Prepare UI Fonts.");
            return font;
        }
    }
}
