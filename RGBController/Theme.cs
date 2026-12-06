using System;
using System.Drawing;
using System.Windows.Forms;

namespace RGBController
{
    public static class Theme
    {
        public static readonly Color Background = Color.FromArgb(29, 30, 32);
        public static readonly Color Card = Color.FromArgb(38, 40, 43);
        public static readonly Color Field = Color.FromArgb(50, 53, 57);
        public static readonly Color Border = Color.FromArgb(68, 72, 78);
        public static readonly Color Accent = Color.FromArgb(105, 193, 247);
        public static readonly Color TextPrimary = Color.FromArgb(244, 245, 247);
        public static readonly Color TextSecondary = Color.FromArgb(193, 198, 205);
        public static readonly Color TextMuted = Color.FromArgb(157, 165, 175);
        public static readonly Font FontTitle = new("Segoe UI", 19f, FontStyle.Bold);
        public static readonly Font FontHeader = new("Segoe UI Semibold", 11f);
        public static readonly Font FontBody = new("Segoe UI", 10f);
        public static readonly Font FontMonospace = new("Consolas", 9f);

        internal static Button Button(string caption, EventHandler action, bool quiet = false)
        {
            var button = new Button { Text = caption, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(10, 4, 10, 4), Cursor = Cursors.Hand, Margin = new Padding(4) };
            StyleFlatButton(button, quiet ? Background : Field, TextPrimary, quiet ? null : Border);
            button.Click += action;
            return button;
        }

        internal static Label Label(string text, bool heading = false)
        {
            var label = new Label { Text = text, AutoSize = true, Margin = new Padding(0, 4, 0, 6) };
            StyleLabel(label, heading ? FontHeader : FontBody, heading ? TextPrimary : TextSecondary);
            return label;
        }

        public static void StyleFlatButton(Button btn, Color backColor, Color foreColor, Color? borderColor = null)
        {
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = backColor;
            btn.ForeColor = foreColor;
            btn.FlatAppearance.BorderSize = borderColor.HasValue ? 1 : 0;
            if (borderColor.HasValue)
            {
                btn.FlatAppearance.BorderColor = borderColor.Value;
            }
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(
                Math.Min(255, backColor.R + 20),
                Math.Min(255, backColor.G + 20),
                Math.Min(255, backColor.B + 20)
            );
            btn.FlatAppearance.MouseDownBackColor = Color.FromArgb(
                Math.Max(0, backColor.R - 20),
                Math.Max(0, backColor.G - 20),
                Math.Max(0, backColor.B - 20)
            );
            btn.Font = FontBody;
        }

        public static void StyleTextBox(TextBox txt)
        {
            txt.BackColor = Card;
            txt.ForeColor = TextPrimary;
            txt.BorderStyle = BorderStyle.FixedSingle;
            txt.Font = FontMonospace;
        }

        public static void StyleLabel(Label lbl, Font font, Color foreColor)
        {
            lbl.Font = font;
            lbl.ForeColor = foreColor;
            lbl.BackColor = Color.Transparent;
        }
    }
}
