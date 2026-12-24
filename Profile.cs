using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

public sealed class ProfileResult
{
    public string Name;
    public int Size;
    public bool Roam;
    public bool Paused;
    public int Design;
}

public static class Profile
{
    private static Form openEditor;

    public static ProfileResult ShowEditor(string name, string mood, int size, bool roam, bool paused, string shortcuts, int design)
    {
        if (openEditor != null && !openEditor.IsDisposed)
        {
            openEditor.Activate();
            return null;
        }

        using (Editor editor = new Editor(name, mood, size, roam, paused, shortcuts, design))
        {
            openEditor = editor;
            try
            {
                return editor.ShowDialog() == DialogResult.OK ? editor.Result : null;
            }
            finally
            {
                openEditor = null;
            }
        }
    }

    private sealed class Editor : Form
    {
        private readonly TextBox nameBox;
        private readonly RadioButton small;
        private readonly RadioButton medium;
        private readonly RadioButton large;
        private readonly CheckBox roamBox;
        private readonly CheckBox pauseBox;
        private readonly Button saveButton;
        private readonly Label errorLabel;
        private readonly ComboBox designBox;

        public ProfileResult Result { get; private set; }

        public Editor(string name, string mood, int size, bool roam, bool paused, string shortcuts, int design)
        {
            Text = "Pippin's profile";
            Font = new Font("Segoe UI", 9F);
            BackColor = Color.FromArgb(255, 251, 245);
            ForeColor = Color.FromArgb(55, 64, 53);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            MaximizeBox = false;
            MinimizeBox = false;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(456, 548);
            MinimumSize = Size;
            KeyPreview = true;

            Label heading = MakeLabel("Hello, " + SafeName(name) + "!", 18F, FontStyle.Bold);
            heading.SetBounds(24, 17, 405, 33);
            heading.AutoEllipsis = true;
            Controls.Add(heading);

            Label subhead = MakeLabel("A little home for your desktop companion", 9F, FontStyle.Regular);
            subhead.ForeColor = Color.FromArgb(113, 117, 105);
            subhead.SetBounds(25, 50, 405, 21);
            Controls.Add(subhead);

            Preview preview = new Preview();
            preview.SetBounds(24, 81, 166, 166);
            preview.AccessibleName = "Preview of selected pet";
            Controls.Add(preview);

            Label moodTitle = MakeLabel("TODAY'S MOOD", 8F, FontStyle.Bold);
            moodTitle.ForeColor = Color.FromArgb(96, 125, 92);
            moodTitle.SetBounds(211, 102, 210, 19);
            Controls.Add(moodTitle);

            Label moodLabel = MakeLabel(string.IsNullOrWhiteSpace(mood) ? "Feeling cozy" : mood.Trim(), 14F, FontStyle.Bold);
            moodLabel.AutoEllipsis = true;
            moodLabel.SetBounds(211, 124, 215, 32);
            Controls.Add(moodLabel);

            Label hint = MakeLabel(Art.Hints[Art.Valid(design) ? design : 0], 9F, FontStyle.Regular);
            hint.ForeColor = Color.FromArgb(113, 117, 105);
            hint.SetBounds(211, 164, 211, 42);
            Controls.Add(hint);

            Label designLabel = MakeLabel("Look", 9F, FontStyle.Bold);
            designLabel.SetBounds(211, 208, 210, 20);
            Controls.Add(designLabel);
            designBox = new ComboBox();
            designBox.DropDownStyle = ComboBoxStyle.DropDownList;
            designBox.DrawMode = DrawMode.OwnerDrawFixed;
            designBox.ItemHeight = 32;
            designBox.MaxDropDownItems = 8;
            designBox.DrawItem += DrawChoice;
            designBox.SetBounds(211, 229, 221, 26);
            designBox.AccessibleName = "Companion look";
            for (int id = 0; id < Art.Names.Length; id++)
                if (Art.Valid(id)) designBox.Items.Add(Art.Names[id]);
            designBox.SelectedItem = Art.Names[Art.Valid(design) ? design : 0];
            designBox.SelectedIndexChanged += delegate {
                preview.Design = SelectedDesign();
                hint.Text = Art.Hints[preview.Design];
                preview.Invalidate();
            };
            preview.Design = SelectedDesign();
            Controls.Add(designBox);

            Label nameLabel = MakeLabel("Name", 9F, FontStyle.Bold);
            nameLabel.SetBounds(24, 263, 175, 21);
            Controls.Add(nameLabel);
            nameBox = new TextBox();
            nameBox.SetBounds(24, 287, 408, 28);
            nameBox.MaxLength = 32;
            nameBox.Text = SafeName(name);
            nameBox.AccessibleName = "Companion name";
            Controls.Add(nameBox);

            Label sizeLabel = MakeLabel("Size", 9F, FontStyle.Bold);
            sizeLabel.SetBounds(24, 328, 160, 22);
            Controls.Add(sizeLabel);
            small = MakeSizeOption("Small", 24, 353, 112);
            medium = MakeSizeOption("Medium", 157, 353, 160);
            large = MakeSizeOption("Large", 302, 353, 208);
            small.Checked = size == 112;
            medium.Checked = size != 112 && size != 208;
            large.Checked = size == 208;

            roamBox = new CheckBox();
            roamBox.Text = "Let my pet wander";
            roamBox.SetBounds(24, 390, 401, 27);
            roamBox.Checked = roam;
            roamBox.AccessibleDescription = "Pippin gently moves around the screen";
            Controls.Add(roamBox);

            pauseBox = new CheckBox();
            pauseBox.Text = "Pause animation";
            pauseBox.SetBounds(24, 419, 401, 27);
            pauseBox.Checked = paused;
            pauseBox.AccessibleDescription = "Keep Pippin still";
            Controls.Add(pauseBox);

            Label shortcutLabel = MakeLabel(string.IsNullOrWhiteSpace(shortcuts) ? "Right-click Pippin or use the tray icon for more options." : shortcuts, 8F, FontStyle.Regular);
            shortcutLabel.ForeColor = Color.FromArgb(113, 117, 105);
            shortcutLabel.SetBounds(24, 454, 408, 37);
            Controls.Add(shortcutLabel);

            errorLabel = MakeLabel("", 8F, FontStyle.Regular);
            errorLabel.ForeColor = Color.FromArgb(164, 62, 54);
            errorLabel.SetBounds(24, 493, 230, 22);
            Controls.Add(errorLabel);

            Button cancelButton = new Button();
            cancelButton.Text = "Cancel";
            cancelButton.SetBounds(251, 495, 82, 32);
            cancelButton.DialogResult = DialogResult.Cancel;
            Controls.Add(cancelButton);
            saveButton = new Button();
            saveButton.Text = "&Save";
            saveButton.SetBounds(342, 495, 90, 32);
            saveButton.BackColor = Color.FromArgb(105, 145, 101);
            saveButton.ForeColor = Color.White;
            saveButton.FlatStyle = FlatStyle.Flat;
            saveButton.FlatAppearance.BorderSize = 0;
            saveButton.Click += SaveClicked;
            Controls.Add(saveButton);
            AcceptButton = saveButton;
            CancelButton = cancelButton;
            Shown += delegate { nameBox.Focus(); nameBox.SelectAll(); };
        }

        private static string SafeName(string value)
        {
            return string.IsNullOrWhiteSpace(value) ? "Pippin" : value.Trim();
        }

        private static Label MakeLabel(string text, float points, FontStyle style)
        {
            Label label = new Label();
            label.UseMnemonic = false;
            label.Text = text;
            label.Font = new Font("Segoe UI", points, style);
            label.TextAlign = ContentAlignment.MiddleLeft;
            return label;
        }

        private RadioButton MakeSizeOption(string caption, int x, int y, int pixels)
        {
            RadioButton option = new RadioButton();
            option.Text = caption;
            option.Tag = pixels;
            option.SetBounds(x, y, 128, 27);
            option.AccessibleName = caption + " companion size";
            Controls.Add(option);
            return option;
        }

        private void DrawChoice(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            e.DrawBackground();
            string name = (string)designBox.Items[e.Index];
            GraphicsState saved = e.Graphics.Save();
            e.Graphics.TranslateTransform(e.Bounds.X + 3, e.Bounds.Y);
            float factor = e.Bounds.Height / 160f;
            e.Graphics.ScaleTransform(factor, factor);
            MeshArt.Preview(e.Graphics, Array.IndexOf(Art.Names, name));
            e.Graphics.Restore(saved);
            Rectangle text = e.Bounds;
            text.X += text.Height + 7;
            text.Width -= text.Height + 7;
            TextRenderer.DrawText(e.Graphics, name, e.Font, text, e.ForeColor,
                TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
            e.DrawFocusRectangle();
        }

        private int SelectedDesign()
        {
            return Array.IndexOf(Art.Names, (string)designBox.SelectedItem);
        }

        private void SaveClicked(object sender, EventArgs e)
        {
            string entered = nameBox.Text.Trim();
            if (entered.Length == 0)
            {
                errorLabel.Text = "Please enter a name.";
                nameBox.Focus();
                return;
            }
            Result = new ProfileResult();
            Result.Name = entered;
            Result.Size = small.Checked ? 112 : large.Checked ? 208 : 160;
            Result.Roam = roamBox.Checked;
            Result.Paused = pauseBox.Checked;
            Result.Design = SelectedDesign();
            DialogResult = DialogResult.OK;
            Close();
        }

        private sealed class Preview : Control
        {
            public int Design { get; set; }

            public Preview()
            {
                DoubleBuffered = true;
                BackColor = Color.FromArgb(245, 249, 237);
                TabStop = false;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush brush = new SolidBrush(BackColor))
                    e.Graphics.FillEllipse(brush, 1, 1, Width - 3, Height - 3);
                GraphicsState state = e.Graphics.Save();
                float side = Math.Min(Width, Height) - 12F;
                e.Graphics.TranslateTransform((Width - side) / 2F, (Height - side) / 2F);
                e.Graphics.ScaleTransform(side / 160F, side / 160F);
                MeshArt.Preview(e.Graphics, Design);
                e.Graphics.Restore(state);
            }
        }
    }
}
