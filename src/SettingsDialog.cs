using System.Runtime.InteropServices;

namespace DiscoClipper;

internal sealed class SettingsDialog : Form
{
    private readonly NumericUpDown limit = new()
    {
        Minimum = AppSettings.MinMb, Maximum = AppSettings.MaxMb, BorderStyle = BorderStyle.FixedSingle
    };
    private readonly TextBox shortcut = new() { ReadOnly = true, ShortcutsEnabled = false, TextAlign = HorizontalAlignment.Center };
    private readonly TextBox path = new() { ReadOnly = true };
    private readonly CheckBox sound = new() { Text = "Record system audio" };
    private readonly CheckBox cursor = new() { Text = "Show mouse pointer in clips" };
    private readonly Label error = new() { ForeColor = Theme.Red };
    private Keys selected;

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public SettingsDialog(AppSettings options, Func<AppSettings, bool> save)
    {
        Text = "Disco Clipper  ·  Settings";
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        StartPosition = FormStartPosition.CenterParent;
        MaximizeBox = MinimizeBox = ShowIcon = false;
        BackColor = Theme.Ink;
        ForeColor = Theme.White;
        Font = new Font("Segoe UI", 10);
        AutoScaleDimensions = new SizeF(96, 96);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(464, 354);
        SuspendLayout();

        void Place(Control control, int x, int y, int width, int height)
        {
            control.SetBounds(x, y, width, height);
            if (control is TextBox or NumericUpDown)
            {
                control.BackColor = Theme.Panel;
                control.ForeColor = Theme.White;
            }
            Controls.Add(control);
        }
        void LabelAt(string text, int x, int y, int width, bool hint = false) =>
            Place(new Label { Text = text, AutoSize = false, ForeColor = hint ? Theme.Muted : Theme.White }, x, y, width, 24);

        LabelAt("Maximum file size", 22, 18, 192);
        limit.Value = options.TargetMb;
        Place(limit, 22, 45, 98, 28);
        LabelAt("MB", 128, 47, 36, true);
        LabelAt("Start / stop shortcut", 222, 18, 210);
        selected = options.Shortcut;
        shortcut.Text = Hotkey.Format(selected);
        shortcut.Enter += (_, _) => shortcut.SelectAll();
        Place(shortcut, 222, 45, 220, 28);
        LabelAt("1 to 500 MB per clip", 22, 76, 195, true);
        LabelAt("Click and press a shortcut", 222, 76, 225, true);

        LabelAt("Save clips to", 22, 119, 310);
        path.Text = options.Folder;
        Place(path, 22, 146, 319, 30);
        var browse = new ToolButton { Text = "Browse…", Fill = Theme.Panel };
        browse.Click += (_, _) =>
        {
            using var picker = new FolderBrowserDialog
            {
                Description = "Save Disco Clipper recordings to", UseDescriptionForTitle = true,
                InitialDirectory = path.Text, ShowNewFolderButton = true
            };
            if (picker.ShowDialog(this) == DialogResult.OK) path.Text = picker.SelectedPath;
        };
        Place(browse, 351, 143, 91, 31);

        sound.Checked = options.SystemAudio;
        cursor.Checked = options.IncludeCursor;
        Place(sound, 22, 195, 412, 25);
        Place(cursor, 22, 224, 412, 25);
        Place(error, 22, 257, 420, 40);
        var cancel = new ToolButton { Text = "Cancel", Fill = Theme.Panel, DialogResult = DialogResult.Cancel };
        var apply = new ToolButton
        {
            Text = "Save", Fill = Theme.Yellow, HoverColor = Color.FromArgb(255, 234, 117), TextColor = Theme.Ink
        };
        apply.Click += (_, _) =>
        {
            if (!Hotkey.IsValid(selected))
            {
                error.Text = "Use a function key, or Ctrl / Alt with a letter or number.";
                return;
            }
            if (!save(options with { Shortcut = selected, TargetMb = (int)limit.Value,
                SystemAudio = sound.Checked, IncludeCursor = cursor.Checked, Folder = path.Text }))
            {
                error.Text = "That shortcut is in use. Try another combination.";
                return;
            }
            DialogResult = DialogResult.OK;
        };
        Place(cancel, 242, 298, 94, 35);
        Place(apply, 346, 298, 96, 35);
        CancelButton = cancel;
        AcceptButton = apply;
        ResumeLayout(true);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!shortcut.Focused || (keyData & Keys.KeyCode) is Keys.Tab or Keys.Escape or Keys.Enter)
            return base.ProcessCmdKey(ref msg, keyData);

        if ((keyData & Keys.KeyCode) is Keys.ControlKey or Keys.ShiftKey or Keys.Menu) return true;
        selected = keyData;
        shortcut.Text = Hotkey.Format(selected);
        error.Text = Hotkey.IsValid(selected) ? "" : "Use a function key, or Ctrl / Alt with a letter or number.";
        return true;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int dark = 1;
        DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
    }
}
