using System;
using System.Drawing;
using System.Windows.Forms;

namespace ShiftsView.UI
{
    /// <summary>Небольшой диалог ввода строки (название точки, имя продавца).</summary>
    public sealed class InputDialog : Form
    {
        private readonly TextBox _textBox;
        private readonly Label _errorLabel;

        public InputDialog(string title, string prompt, string initialValue, int maxLength)
        {
            Text = title;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowInTaskbar = false;
            ClientSize = new Size(430, 160);
            Font = new Font("Segoe UI", 9f, FontStyle.Regular, GraphicsUnit.Point);
            AutoScaleMode = AutoScaleMode.Font;
            Padding = new Padding(14);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 1,
                RowCount = 4
            };
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var promptLabel = new Label
            {
                Text = prompt,
                AutoSize = true,
                MaximumSize = new Size(390, 0),
                Margin = new Padding(0, 0, 0, 8)
            };
            layout.Controls.Add(promptLabel, 0, 0);

            _textBox = new TextBox
            {
                Dock = DockStyle.Top,
                Text = initialValue ?? string.Empty,
                MaxLength = maxLength
            };
            layout.Controls.Add(_textBox, 0, 1);

            _errorLabel = new Label
            {
                Text = string.Empty,
                AutoSize = true,
                ForeColor = ColorTranslator.FromHtml("#B91C1C"),
                Margin = new Padding(0, 6, 0, 0)
            };
            layout.Controls.Add(_errorLabel, 0, 2);

            var buttons = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.RightToLeft,
                Dock = DockStyle.Fill,
                AutoSize = true,
                Margin = new Padding(0, 8, 0, 0)
            };
            var cancelButton = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(88, 28) };
            var okButton = new Button { Text = "OK", DialogResult = DialogResult.None, AutoSize = true, MinimumSize = new Size(88, 28) };
            okButton.Click += OkButtonOnClick;
            buttons.Controls.Add(cancelButton);
            buttons.Controls.Add(okButton);
            layout.Controls.Add(buttons, 0, 3);

            Controls.Add(layout);
            AcceptButton = okButton;
            CancelButton = cancelButton;
            Shown += (sender, args) =>
            {
                _textBox.Focus();
                _textBox.SelectAll();
            };
        }

        public string Value
        {
            get { return _textBox.Text.Trim(); }
        }

        public int MaxLength
        {
            get { return _textBox.MaxLength; }
        }

        private void OkButtonOnClick(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(_textBox.Text))
            {
                _errorLabel.Text = "Введите значение.";
                _textBox.Focus();
                return;
            }

            DialogResult = DialogResult.OK;
            Close();
        }

        public static string Ask(IWin32Window owner, string title, string prompt, string initialValue, int maxLength)
        {
            using (var dialog = new InputDialog(title, prompt, initialValue, maxLength))
            {
                return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.Value : null;
            }
        }
    }
}
