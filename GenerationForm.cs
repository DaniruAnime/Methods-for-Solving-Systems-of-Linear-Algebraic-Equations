using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace LinearSystemsWinFormsMono
{
    public sealed class GenerationOptions
    {
        public int Size;
        public int Minimum;
        public int Maximum;
        public bool DiagonalDominance;
    }

    public sealed class GenerationForm : Form
    {
        private TextBox sizeBox;
        private TextBox minBox;
        private TextBox maxBox;
        private CheckBox diagonalBox;
        public GenerationOptions Options { get; private set; }

        public GenerationForm(int currentSize)
        {
            Text = "Генерация СЛАУ";
            ClientSize = new Size(560, 300);
            MinimumSize = new Size(540, 330);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.FromArgb(238, 239, 236);
            Font = new Font("Segoe UI", 9F);

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.Padding = new Padding(18, 16, 18, 14);
            layout.ColumnCount = 2;
            layout.RowCount = 5;
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 57F));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 43F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 48F));
            Controls.Add(layout);

            AddLabel(layout, "Размер системы N (2–50):", 0);
            sizeBox = CreateInput(Math.Max(2, Math.Min(50, currentSize)).ToString(CultureInfo.InvariantCulture));
            layout.Controls.Add(sizeBox, 1, 0);

            AddLabel(layout, "Минимум коэффициента:", 1);
            minBox = CreateInput("-9");
            layout.Controls.Add(minBox, 1, 1);

            AddLabel(layout, "Максимум коэффициента:", 2);
            maxBox = CreateInput("9");
            layout.Controls.Add(maxBox, 1, 2);

            Panel optionsPanel = new Panel();
            optionsPanel.Dock = DockStyle.Fill;
            optionsPanel.Padding = new Padding(0, 7, 0, 0);
            layout.Controls.Add(optionsPanel, 0, 3);
            layout.SetColumnSpan(optionsPanel, 2);

            diagonalBox = new CheckBox();
            diagonalBox.Text = "Строгое диагональное преобладание";
            diagonalBox.Checked = true;
            diagonalBox.AutoSize = true;
            diagonalBox.Location = new Point(0, 2);
            optionsPanel.Controls.Add(diagonalBox);

            Label rangeNote = new Label();
            rangeNote.Text = "При включённом режиме диагональные коэффициенты A автоматически увеличиваются и могут выйти за заданный диапазон. Это повышает вероятность единственного решения.";
            rangeNote.Location = new Point(0, 30);
            rangeNote.Size = new Size(500, 48);
            rangeNote.ForeColor = Color.FromArgb(105, 111, 117);
            optionsPanel.Controls.Add(rangeNote);

            FlowLayoutPanel buttons = new FlowLayoutPanel();
            buttons.FlowDirection = FlowDirection.RightToLeft;
            buttons.Dock = DockStyle.Fill;
            buttons.WrapContents = false;
            buttons.Padding = new Padding(0, 7, 0, 0);
            Button generateButton = new Button();
            generateButton.Text = "Сгенерировать";
            generateButton.Width = 132;
            generateButton.Height = 30;
            generateButton.Click += OnAccept;
            Button cancelButton = new Button();
            cancelButton.Text = "Отмена";
            cancelButton.Width = 90;
            cancelButton.Height = 30;
            cancelButton.DialogResult = DialogResult.Cancel;
            buttons.Controls.Add(generateButton);
            buttons.Controls.Add(cancelButton);
            layout.Controls.Add(buttons, 0, 4);
            layout.SetColumnSpan(buttons, 2);
            AcceptButton = generateButton;
            CancelButton = cancelButton;
        }

        private static TextBox CreateInput(string value)
        {
            TextBox control = new TextBox();
            control.Text = value;
            control.Dock = DockStyle.Fill;
            control.TextAlign = HorizontalAlignment.Left;
            control.Multiline = false;
            control.Margin = new Padding(3, 7, 3, 7);
            control.BorderStyle = BorderStyle.FixedSingle;
            control.BackColor = Color.White;
            control.ForeColor = Color.FromArgb(35, 40, 45);
            control.Font = new Font("Segoe UI", 10F, FontStyle.Regular);
            return control;
        }

        private static void AddLabel(TableLayoutPanel layout, string text, int row)
        {
            Label label = new Label();
            label.Text = text;
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.AutoEllipsis = true;
            layout.Controls.Add(label, 0, row);
        }

        private void OnAccept(object sender, EventArgs e)
        {
            int n, minimum, maximum;
            if (!int.TryParse(sizeBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < 2 || n > 50)
            {
                ShowInputError("Размер системы N должен быть целым числом от 2 до 50.", sizeBox);
                return;
            }
            if (!int.TryParse(minBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out minimum) || minimum < -100000 || minimum > 100000)
            {
                ShowInputError("Минимум коэффициента должен быть целым числом от −100000 до 100000.", minBox);
                return;
            }
            if (!int.TryParse(maxBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out maximum) || maximum < -100000 || maximum > 100000)
            {
                ShowInputError("Максимум коэффициента должен быть целым числом от −100000 до 100000.", maxBox);
                return;
            }
            if (minimum > maximum)
            {
                ShowInputError("Минимум коэффициента не может быть больше максимума.", minBox);
                return;
            }

            Options = new GenerationOptions();
            Options.Size = n;
            Options.Minimum = minimum;
            Options.Maximum = maximum;
            Options.DiagonalDominance = diagonalBox.Checked;
            DialogResult = DialogResult.OK;
            Close();
        }

        private void ShowInputError(string message, Control control)
        {
            MessageBox.Show(this, message, "Проверка данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            control.Focus();
            if (control is TextBox) ((TextBox)control).SelectAll();
        }
    }
}
