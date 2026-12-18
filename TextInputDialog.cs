using System.Drawing;
using System.Windows.Forms;

namespace LinearSystemsWinFormsMono
{
    public sealed class TextInputDialog : Form
    {
        private TextBox valueBox;
        public string ValueText { get { return valueBox.Text.Trim(); } }

        public TextInputDialog(string title, string prompt, string initialValue)
        {
            Text = title;
            Width = 640;
            Height = 190;
            MinimumSize = new Size(560, 180);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.FromArgb(238, 239, 236);
            Font = new Font("Segoe UI", 9F);

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.Padding = new Padding(14);
            layout.ColumnCount = 1;
            layout.RowCount = 3;
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            Controls.Add(layout);

            Label label = new Label();
            label.Text = prompt;
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.AutoEllipsis = true;
            layout.Controls.Add(label, 0, 0);

            valueBox = new TextBox();
            valueBox.Dock = DockStyle.Fill;
            valueBox.Text = initialValue ?? string.Empty;
            layout.Controls.Add(valueBox, 0, 1);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.WrapContents = false;
            Button ok = new Button();
            ok.Text = "Продолжить";
            ok.Width = 105;
            ok.Height = 30;
            ok.DialogResult = DialogResult.OK;
            Button cancel = new Button();
            cancel.Text = "Отмена";
            cancel.Width = 90;
            cancel.Height = 30;
            cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            layout.Controls.Add(buttons, 0, 2);
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }

    public sealed class GoogleExportDialog : Form
    {
        private TextBox urlBox;
        private TextBox tokenBox;
        public string Endpoint { get { return urlBox.Text.Trim(); } }
        public string Token { get { return tokenBox.Text; } }

        public GoogleExportDialog()
        {
            Text = "Экспорт в Google Sheets";
            Width = 700;
            Height = 250;
            MinimumSize = new Size(620, 230);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.FromArgb(238, 239, 236);
            Font = new Font("Segoe UI", 9F);

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.Padding = new Padding(14);
            layout.ColumnCount = 1;
            layout.RowCount = 5;
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            Controls.Add(layout);

            Label urlLabel = new Label();
            urlLabel.Text = "URL развернутого Google Apps Script Web App:";
            urlLabel.Dock = DockStyle.Fill;
            layout.Controls.Add(urlLabel, 0, 0);
            urlBox = new TextBox();
            urlBox.Dock = DockStyle.Fill;
            layout.Controls.Add(urlBox, 0, 1);

            Label tokenLabel = new Label();
            tokenLabel.Text = "Секретный токен (должен совпадать с токеном в Apps Script):";
            tokenLabel.Dock = DockStyle.Fill;
            layout.Controls.Add(tokenLabel, 0, 2);
            tokenBox = new TextBox();
            tokenBox.Dock = DockStyle.Fill;
            tokenBox.UseSystemPasswordChar = true;
            layout.Controls.Add(tokenBox, 0, 3);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.Dock = DockStyle.Fill;
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.WrapContents = false;
            Button ok = new Button();
            ok.Text = "Экспортировать";
            ok.Width = 120;
            ok.Height = 30;
            ok.DialogResult = DialogResult.OK;
            Button cancel = new Button();
            cancel.Text = "Отмена";
            cancel.Width = 90;
            cancel.Height = 30;
            cancel.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(ok);
            buttons.Controls.Add(cancel);
            layout.Controls.Add(buttons, 0, 4);
            AcceptButton = ok;
            CancelButton = cancel;
        }
    }
}
