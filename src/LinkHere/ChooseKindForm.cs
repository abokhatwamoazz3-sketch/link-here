using LinkHere.Core;

namespace LinkHere;

/// <summary>Asks which kind of link to make, showing for each kind whether it works here and why.</summary>
internal sealed class ChooseKindForm : Form
{
    public LinkKind? Chosen { get; private set; }

    public ChooseKindForm(Picked picked, string destFolder, IReadOnlyList<Verdict> verdicts)
    {
        Text = "link-here";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(12);

        var flow = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false };
        flow.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(520, 0), Text = $"Make a link in\n{destFolder}\n\npointing to\n{picked.Path}" });
        foreach (var v in verdicts)
        {
            var b = new Button { Text = "Make a " + LinkRules.Label(v.Kind), AutoSize = true, Enabled = v.Allowed, Margin = new Padding(3, 12, 3, 0) };
            var kind = v.Kind;
            b.Click += (_, _) => { Chosen = kind; DialogResult = DialogResult.OK; Close(); };
            flow.Controls.Add(b);
            flow.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(520, 0), ForeColor = v.Allowed ? SystemColors.ControlText : Color.DimGray, Text = v.Reason });
        }
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Margin = new Padding(3, 16, 3, 3) };
        flow.Controls.Add(cancel);
        CancelButton = cancel;
        Controls.Add(flow);
    }
}
