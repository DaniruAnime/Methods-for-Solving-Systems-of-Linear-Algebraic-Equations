using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace LinearSystemsWinFormsMono
{
    public sealed class MainForm : Form
    {
        private DataGridView inputGrid;
        private DataGridView resultsGrid;
        private HScrollBar resultsHorizontalScrollBar;
        private int visibleVectorColumnCount = 1;
        private bool updatingResultsScroll;
        private CheckBox gaussianMethodCheckBox;
        private CheckBox gaussJordanMethodCheckBox;
        private CheckBox cramerMethodCheckBox;
        private ToolStripStatusLabel statusLabel;
        private ToolStripMenuItem calculateMenuItem;
        private ToolStripMenuItem generateMenuItem;
        private ToolStripMenuItem clearMenuItem;
        private ToolStripMenuItem resizeMenuItem;
        private ToolStripMenuItem importExcelMenuItem;
        private ToolStripMenuItem importGoogleMenuItem;
        private ToolStripMenuItem exportExcelMenuItem;
        private ToolStripMenuItem exportGoogleMenuItem;
        private Label inputSizeLabel;
        private Label resultsPlaceholder;
        private Label resultsSummaryLabel;
        private SplitContainer inputSplit;
        private int size = 2;
        private IList<SolveResult> lastResults;
        private bool isBusy;
        private bool isLoadingData;

        private static readonly Color WindowColor = Color.FromArgb(238, 239, 236);
        private static readonly Color SurfaceColor = Color.White;
        private static readonly Color HeaderColor = Color.FromArgb(226, 229, 232);
        private static readonly Color BorderColor = Color.FromArgb(190, 195, 199);
        private static readonly Color AccentColor = Color.FromArgb(48, 105, 166);
        private static readonly Color TextColor = Color.FromArgb(35, 40, 45);
        private static readonly Color MutedTextColor = Color.FromArgb(105, 111, 117);

        public MainForm()
        {
            Text = "Методы решения систем линейных уравнений";
            Width = 1360;
            Height = 880;
            MinimumSize = new Size(1000, 720);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = WindowColor;
            Font = new Font("Segoe UI", 9F, FontStyle.Regular);

            BuildInterface();
            SetDefaultExample();
            FormClosing += OnMainFormClosing;
        }

        private void BuildInterface()
        {
            MenuStrip menu = BuildMenu();

            StatusStrip status = new StatusStrip();
            status.SizingGrip = false;
            status.BackColor = HeaderColor;
            status.ForeColor = TextColor;
            statusLabel = new ToolStripStatusLabel("Готово. Заполните систему или используйте пример.");
            statusLabel.Spring = true;
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            status.Items.Add(statusLabel);

            TableLayoutPanel root = new TableLayoutPanel();
            root.Dock = DockStyle.Fill;
            root.BackColor = WindowColor;
            root.Padding = new Padding(10, 7, 10, 7);
            root.ColumnCount = 1;
            root.RowCount = 5;
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 36F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 38F));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 64F));

            Label inputTitle = CreateSectionTitle("Исходная система", "Введите коэффициенты матрицы A и вектор B.");
            root.Controls.Add(inputTitle, 0, 0);

            Panel inputCard = CreateSurfacePanel();
            inputSplit = new SplitContainer();
            inputSplit.Dock = DockStyle.Fill;
            inputSplit.Orientation = Orientation.Vertical;
            inputSplit.SplitterWidth = 6;
            inputSplit.BackColor = BorderColor;
            inputSplit.SizeChanged += delegate { AdjustInputSplitDistance(); };

            inputGrid = new DataGridView();
            ConfigureGrid(inputGrid, false);
            inputGrid.AllowUserToAddRows = false;
            inputGrid.AllowUserToDeleteRows = false;
            inputGrid.AllowUserToResizeRows = false;
            // Row headers are hidden: Mono draws the current-row arrow over row-header text.
            // A dedicated read-only first column displays equation labels instead.
            inputGrid.RowHeadersVisible = false;
            inputGrid.RowTemplate.Height = 34;
            inputGrid.CellValueChanged += OnInputChanged;
            inputGrid.RowsRemoved += OnInputChangedRows;
            inputGrid.CellEndEdit += OnInputEndEdit;
            inputGrid.SizeChanged += delegate { AdjustInputColumns(); };
            inputSplit.Panel1.Controls.Add(inputGrid);

            Panel inputInfo = new Panel();
            inputInfo.Dock = DockStyle.Fill;
            inputInfo.BackColor = Color.FromArgb(247, 248, 249);
            inputInfo.Padding = new Padding(14);

            TableLayoutPanel infoLayout = new TableLayoutPanel();
            infoLayout.Dock = DockStyle.Fill;
            infoLayout.ColumnCount = 1;
            infoLayout.RowCount = 4;
            infoLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            infoLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            infoLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 50F));
            infoLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            infoLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            inputInfo.Controls.Add(infoLayout);

            Label infoHeading = new Label();
            infoHeading.Text = "Математическая модель";
            infoHeading.Font = new Font(Font, FontStyle.Bold);
            infoHeading.ForeColor = TextColor;
            infoHeading.Dock = DockStyle.Fill;
            infoLayout.Controls.Add(infoHeading, 0, 0);

            Label equationLabel = new Label();
            equationLabel.Text = "A · X + B = 0\r\nA · X = −B";
            equationLabel.Font = new Font("Segoe UI", 11F, FontStyle.Bold);
            equationLabel.ForeColor = AccentColor;
            equationLabel.Dock = DockStyle.Fill;
            infoLayout.Controls.Add(equationLabel, 0, 1);

            inputSizeLabel = new Label();
            inputSizeLabel.Dock = DockStyle.Fill;
            inputSizeLabel.ForeColor = TextColor;
            inputSizeLabel.Font = new Font(Font, FontStyle.Bold);
            infoLayout.Controls.Add(inputSizeLabel, 0, 2);

            Label inputHelp = new Label();
            inputHelp.Dock = DockStyle.Fill;
            inputHelp.ForeColor = MutedTextColor;
            inputHelp.Text =
                "Столбцы A1…AN — коэффициенты матрицы A. Последний столбец B — свободный коэффициент со знаком из исходного уравнения.\r\n\r\n" +
                "Пример: 2x + y − 5 = 0 → A1 = 2, A2 = 1, B = −5.\r\n\r\n" +
                "Размер N: от 2 до 50. Все ячейки должны содержать конечные числа. При N > 8 используйте горизонтальную прокрутку.";
            inputHelp.Font = new Font(Font.FontFamily, 8.8F, FontStyle.Regular);
            inputHelp.Padding = new Padding(0, 8, 2, 0);
            infoLayout.Controls.Add(inputHelp, 0, 3);
            inputSplit.Panel2.Controls.Add(inputInfo);

            inputCard.Controls.Add(inputSplit);
            root.Controls.Add(inputCard, 0, 1);

            // Панель выбора методов размещена отдельно от таблицы результатов.
            // По умолчанию включены все три метода.
            Panel methodSelectionPanel = new Panel();
            methodSelectionPanel.Dock = DockStyle.Fill;
            methodSelectionPanel.BackColor = WindowColor;

            FlowLayoutPanel methodSelectionFlow = new FlowLayoutPanel();
            methodSelectionFlow.Dock = DockStyle.Fill;
            methodSelectionFlow.FlowDirection = FlowDirection.LeftToRight;
            methodSelectionFlow.WrapContents = false;
            methodSelectionFlow.AutoScroll = true;
            methodSelectionFlow.Padding = new Padding(2, 5, 2, 2);

            Label methodSelectionLabel = new Label();
            methodSelectionLabel.Text = "Методы расчёта:";
            methodSelectionLabel.AutoSize = true;
            methodSelectionLabel.Font = new Font(Font, FontStyle.Bold);
            methodSelectionLabel.ForeColor = TextColor;
            methodSelectionLabel.Margin = new Padding(2, 3, 14, 0);
            methodSelectionFlow.Controls.Add(methodSelectionLabel);

            gaussianMethodCheckBox = CreateMethodCheckBox("Гаусс", true);
            gaussJordanMethodCheckBox = CreateMethodCheckBox("Жордана — Гаусса", true);
            cramerMethodCheckBox = CreateMethodCheckBox("Крамера", true);
            methodSelectionFlow.Controls.Add(gaussianMethodCheckBox);
            methodSelectionFlow.Controls.Add(gaussJordanMethodCheckBox);
            methodSelectionFlow.Controls.Add(cramerMethodCheckBox);

            Label methodSelectionHint = new Label();
            methodSelectionHint.Text = "Отметьте один или несколько методов перед расчётом.";
            methodSelectionHint.AutoSize = true;
            methodSelectionHint.ForeColor = MutedTextColor;
            methodSelectionHint.Margin = new Padding(16, 4, 2, 0);
            methodSelectionFlow.Controls.Add(methodSelectionHint);
            methodSelectionPanel.Controls.Add(methodSelectionFlow);
            root.Controls.Add(methodSelectionPanel, 0, 2);

            Label resultsTitle = CreateSectionTitle("Результаты решения", "Вектор X, время, невязка и диагностика по выбранным методам.");
            root.Controls.Add(resultsTitle, 0, 3);

            Panel resultsCard = CreateSurfacePanel();

            // Внешняя таблица размещает область данных, горизонтальную полосу
            // и нижнюю сводку в отдельных строках. Это исключает перекрытие полосы
            // нижней панелью в Mono WinForms.
            TableLayoutPanel resultsCardLayout = new TableLayoutPanel();
            resultsCardLayout.Dock = DockStyle.Fill;
            resultsCardLayout.Margin = new Padding(0);
            resultsCardLayout.Padding = new Padding(0);
            resultsCardLayout.ColumnCount = 1;
            resultsCardLayout.RowCount = 2;
            resultsCardLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            resultsCardLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            resultsCardLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));

            TableLayoutPanel resultsLayout = new TableLayoutPanel();
            resultsLayout.Dock = DockStyle.Fill;
            resultsLayout.Margin = new Padding(0);
            resultsLayout.Padding = new Padding(0);
            resultsLayout.ColumnCount = 1;
            resultsLayout.RowCount = 2;
            resultsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            resultsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            resultsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30F));

            Panel resultsGridHost = new Panel();
            resultsGridHost.Dock = DockStyle.Fill;
            resultsGridHost.BackColor = SurfaceColor;

            resultsGrid = new DataGridView();
            ConfigureGrid(resultsGrid, true);
            resultsGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            resultsGrid.Visible = false;
            resultsGrid.AllowUserToAddRows = false;
            resultsGrid.AllowUserToDeleteRows = false;
            resultsGrid.ReadOnly = true;
            resultsGrid.RowHeadersVisible = false;
            resultsGrid.RowTemplate.Height = 36;
            // X-столбцы переключаются собственной полосой под таблицей:
            // это надёжнее встроенной горизонтальной прокрутки в Mono WinForms.
            resultsGrid.ScrollBars = ScrollBars.Vertical;
            resultsGrid.SizeChanged += delegate { UpdateResultsHorizontalScroll(); };
            resultsGridHost.SizeChanged += delegate { UpdateResultsHorizontalScroll(); };
            resultsGridHost.Controls.Add(resultsGrid);

            resultsPlaceholder = new Label();
            resultsPlaceholder.Dock = DockStyle.Fill;
            resultsPlaceholder.BackColor = SurfaceColor;
            resultsPlaceholder.ForeColor = MutedTextColor;
            resultsPlaceholder.TextAlign = ContentAlignment.MiddleCenter;
            resultsPlaceholder.Font = new Font(Font.FontFamily, 10F, FontStyle.Italic);
            resultsPlaceholder.Text = "Результаты пока не рассчитаны.\r\nВыберите методы и нажмите «Действия → Рассчитать выбранными методами».";
            resultsGridHost.Controls.Add(resultsPlaceholder);
            resultsPlaceholder.BringToFront();

            Panel horizontalScrollPanel = new Panel();
            horizontalScrollPanel.Dock = DockStyle.Fill;
            horizontalScrollPanel.BackColor = Color.FromArgb(247, 248, 249);
            horizontalScrollPanel.Padding = new Padding(7, 3, 7, 3);

            TableLayoutPanel horizontalScrollLayout = new TableLayoutPanel();
            horizontalScrollLayout.Dock = DockStyle.Fill;
            horizontalScrollLayout.Margin = new Padding(0);
            horizontalScrollLayout.Padding = new Padding(0);
            horizontalScrollLayout.ColumnCount = 2;
            horizontalScrollLayout.RowCount = 1;
            horizontalScrollLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105F));
            horizontalScrollLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            horizontalScrollLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            Label horizontalScrollLabel = new Label();
            horizontalScrollLabel.Text = "Столбцы X:";
            horizontalScrollLabel.Dock = DockStyle.Fill;
            horizontalScrollLabel.TextAlign = ContentAlignment.MiddleLeft;
            horizontalScrollLabel.ForeColor = MutedTextColor;
            horizontalScrollLabel.Font = new Font(Font.FontFamily, 8.5F, FontStyle.Regular);

            resultsHorizontalScrollBar = new HScrollBar();
            resultsHorizontalScrollBar.Dock = DockStyle.Fill;
            resultsHorizontalScrollBar.Minimum = 0;
            resultsHorizontalScrollBar.Maximum = 0;
            resultsHorizontalScrollBar.SmallChange = 1;
            resultsHorizontalScrollBar.LargeChange = 1;
            resultsHorizontalScrollBar.Enabled = false;
            resultsHorizontalScrollBar.Visible = true;
            resultsHorizontalScrollBar.ValueChanged += OnResultsHorizontalScrollChanged;
            horizontalScrollLayout.Controls.Add(horizontalScrollLabel, 0, 0);
            horizontalScrollLayout.Controls.Add(resultsHorizontalScrollBar, 1, 0);
            horizontalScrollPanel.Controls.Add(horizontalScrollLayout);

            resultsLayout.Controls.Add(resultsGridHost, 0, 0);
            resultsLayout.Controls.Add(horizontalScrollPanel, 0, 1);
            resultsCardLayout.Controls.Add(resultsLayout, 0, 0);

            Panel resultsFooter = new Panel();
            resultsFooter.Dock = DockStyle.Fill;
            resultsFooter.Margin = new Padding(0);
            resultsFooter.BackColor = Color.FromArgb(247, 248, 249);
            resultsFooter.Padding = new Padding(8, 0, 8, 0);
            resultsSummaryLabel = new Label();
            resultsSummaryLabel.Dock = DockStyle.Fill;
            resultsSummaryLabel.TextAlign = ContentAlignment.MiddleLeft;
            resultsSummaryLabel.ForeColor = MutedTextColor;
            resultsSummaryLabel.Text = "Невязка = max |A·X+B|. Чем меньше значение, тем точнее выполняется исходная система.";
            resultsFooter.Controls.Add(resultsSummaryLabel);
            resultsCardLayout.Controls.Add(resultsFooter, 0, 1);

            resultsCard.Controls.Add(resultsCardLayout);
            root.Controls.Add(resultsCard, 0, 4);

            Controls.Add(root);
            Controls.Add(status);
            Controls.Add(menu);
            Shown += delegate
            {
                AdjustInputSplitDistance();
                UpdateResultsHorizontalScroll();
            };
            MainMenuStrip = menu;
            menu.Dock = DockStyle.Top;
            status.Dock = DockStyle.Bottom;
            root.Dock = DockStyle.Fill;

            UpdateInputMeta();
        }

        private CheckBox CreateMethodCheckBox(string text, bool isChecked)
        {
            CheckBox checkBox = new CheckBox();
            checkBox.Text = text;
            checkBox.Checked = isChecked;
            checkBox.AutoSize = true;
            checkBox.ForeColor = TextColor;
            checkBox.Font = new Font(Font.FontFamily, 9F, FontStyle.Regular);
            checkBox.Margin = new Padding(2, 3, 12, 0);
            return checkBox;
        }

        private MenuStrip BuildMenu()
        {
            MenuStrip menu = new MenuStrip();
            menu.BackColor = HeaderColor;
            menu.ForeColor = TextColor;
            menu.Font = new Font(Font.FontFamily, 9F, FontStyle.Regular);
            menu.RenderMode = ToolStripRenderMode.System;

            ToolStripMenuItem fileMenu = new ToolStripMenuItem("Файл");
            importExcelMenuItem = new ToolStripMenuItem("Открыть Excel / CSV / TSV...", null, ImportFile);
            importGoogleMenuItem = new ToolStripMenuItem("Загрузить из Google Sheets...", null, ImportGoogle);
            exportExcelMenuItem = new ToolStripMenuItem("Экспортировать в Excel (.xlsx)...", null, ExportExcel);
            exportGoogleMenuItem = new ToolStripMenuItem("Экспортировать в Google Sheets...", null, ExportGoogle);
            fileMenu.DropDownItems.Add(importExcelMenuItem);
            fileMenu.DropDownItems.Add(importGoogleMenuItem);
            fileMenu.DropDownItems.Add(new ToolStripSeparator());
            fileMenu.DropDownItems.Add(exportExcelMenuItem);
            fileMenu.DropDownItems.Add(exportGoogleMenuItem);
            fileMenu.DropDownItems.Add(new ToolStripSeparator());
            fileMenu.DropDownItems.Add(new ToolStripMenuItem("Выход", null, delegate { Close(); }));

            ToolStripMenuItem actionsMenu = new ToolStripMenuItem("Действия");
            generateMenuItem = new ToolStripMenuItem("Сгенерировать систему...", null, GenerateSystem);
            resizeMenuItem = new ToolStripMenuItem("Изменить размер системы...", null, ChangeSize);
            calculateMenuItem = new ToolStripMenuItem("Рассчитать выбранными методами", null, CalculateAll);
            clearMenuItem = new ToolStripMenuItem("Очистить данные", null, ClearData);
            calculateMenuItem.ShortcutKeys = Keys.Control | Keys.Enter;
            actionsMenu.DropDownItems.Add(generateMenuItem);
            actionsMenu.DropDownItems.Add(resizeMenuItem);
            actionsMenu.DropDownItems.Add(new ToolStripSeparator());
            actionsMenu.DropDownItems.Add(calculateMenuItem);
            actionsMenu.DropDownItems.Add(clearMenuItem);

            menu.Items.Add(fileMenu);
            menu.Items.Add(actionsMenu);
            return menu;
        }

        private static Panel CreateSurfacePanel()
        {
            Panel panel = new Panel();
            panel.Dock = DockStyle.Fill;
            panel.BackColor = SurfaceColor;
            panel.BorderStyle = BorderStyle.FixedSingle;
            return panel;
        }

        private Label CreateSectionTitle(string title, string subtitle)
        {
            Label label = new Label();
            label.Dock = DockStyle.Fill;
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.ForeColor = TextColor;
            label.Font = new Font(Font.FontFamily, 9.5F, FontStyle.Bold);
            label.Text = title + "    —    " + subtitle;
            label.AutoEllipsis = true;
            return label;
        }

        private static void ConfigureGrid(DataGridView grid, bool readOnly)
        {
            grid.Dock = DockStyle.Fill;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            grid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = 34;
            grid.RowHeadersWidthSizeMode = DataGridViewRowHeadersWidthSizeMode.DisableResizing;
            grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            grid.MultiSelect = false;
            grid.AllowUserToResizeRows = false;
            grid.BackgroundColor = SurfaceColor;
            grid.BorderStyle = BorderStyle.None;
            grid.GridColor = Color.FromArgb(218, 222, 226);
            grid.EnableHeadersVisualStyles = false;
            grid.ColumnHeadersDefaultCellStyle.BackColor = HeaderColor;
            grid.ColumnHeadersDefaultCellStyle.ForeColor = TextColor;
            grid.ColumnHeadersDefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Bold);
            grid.ColumnHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
            grid.RowHeadersDefaultCellStyle.BackColor = Color.FromArgb(242, 244, 246);
            grid.RowHeadersDefaultCellStyle.ForeColor = TextColor;
            grid.RowHeadersDefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            grid.DefaultCellStyle.BackColor = SurfaceColor;
            grid.DefaultCellStyle.ForeColor = TextColor;
            grid.DefaultCellStyle.SelectionBackColor = Color.FromArgb(205, 224, 245);
            grid.DefaultCellStyle.SelectionForeColor = TextColor;
            grid.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight;
            grid.DefaultCellStyle.Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            grid.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            grid.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(248, 249, 250);
            grid.ReadOnly = readOnly;
            grid.StandardTab = true;
        }

        private void SetDefaultExample()
        {
            double[,] a = new double[,] { { 2, 1 }, { 1, 3 } };
            double[] b = new double[] { -5, -6 };
            SetInputData(new LinearSystemData(a, b));
            statusLabel.Text = "Загружен пример 2×2. Выберите методы и нажмите «Действия → Рассчитать выбранными методами» или измените коэффициенты.";
        }

        private void CreateInputGridStructure(int matrixSize)
        {
            inputGrid.Columns.Clear();
            inputGrid.Rows.Clear();
            inputGrid.RowHeadersVisible = false;

            DataGridViewTextBoxColumn equationColumn = new DataGridViewTextBoxColumn();
            equationColumn.Name = "Equation";
            equationColumn.HeaderText = "Уравнение";
            equationColumn.ReadOnly = true;
            equationColumn.SortMode = DataGridViewColumnSortMode.NotSortable;
            equationColumn.MinimumWidth = 142;
            equationColumn.Width = 146;
            equationColumn.Frozen = true;
            equationColumn.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            equationColumn.DefaultCellStyle.BackColor = Color.FromArgb(242, 244, 246);
            equationColumn.DefaultCellStyle.SelectionBackColor = Color.FromArgb(242, 244, 246);
            equationColumn.DefaultCellStyle.Padding = new Padding(7, 0, 4, 0);
            inputGrid.Columns.Add(equationColumn);

            for (int col = 0; col < matrixSize; col++)
            {
                DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
                column.Name = "A" + (col + 1);
                column.HeaderText = "A" + (col + 1);
                column.SortMode = DataGridViewColumnSortMode.NotSortable;
                column.MinimumWidth = 72;
                inputGrid.Columns.Add(column);
            }

            DataGridViewTextBoxColumn bColumn = new DataGridViewTextBoxColumn();
            bColumn.Name = "B";
            bColumn.HeaderText = "B";
            bColumn.SortMode = DataGridViewColumnSortMode.NotSortable;
            bColumn.MinimumWidth = 78;
            bColumn.DefaultCellStyle.BackColor = Color.FromArgb(242, 247, 253);
            inputGrid.Columns.Add(bColumn);

            inputGrid.Rows.Add(matrixSize);
            for (int row = 0; row < matrixSize; row++)
                inputGrid.Rows[row].Cells[0].Value = "Уравнение " + (row + 1);
        }

        private void SetInputData(LinearSystemData data)
        {
            isLoadingData = true;
            try
            {
                size = data.Size;
                CreateInputGridStructure(size);
                for (int row = 0; row < size; row++)
                {
                    for (int col = 0; col < size; col++)
                        inputGrid.Rows[row].Cells[col + 1].Value = NumberParser.Format(data.A[row, col]);
                    inputGrid.Rows[row].Cells[size + 1].Value = NumberParser.Format(data.B[row]);
                }
            }
            finally { isLoadingData = false; }
            AdjustInputColumns();
            UpdateInputMeta();
            ClearResults();
        }

        private void SetEmptyInputData(int newSize)
        {
            isLoadingData = true;
            try
            {
                size = newSize;
                CreateInputGridStructure(size);
                for (int row = 0; row < size; row++)
                {
                    for (int col = 1; col <= size + 1; col++)
                        inputGrid.Rows[row].Cells[col].Value = string.Empty;
                }
            }
            finally { isLoadingData = false; }
            AdjustInputColumns();
            UpdateInputMeta();
            ClearResults();
        }

        private void AdjustInputSplitDistance()
        {
            if (inputSplit == null || inputSplit.Width < 700) return;
            int maximum = inputSplit.Width - inputSplit.SplitterWidth - 245;
            int desired = (int)(inputSplit.Width * 0.69);
            desired = Math.Max(420, Math.Min(desired, maximum));
            if (desired > 0 && desired != inputSplit.SplitterDistance)
            {
                try { inputSplit.SplitterDistance = desired; }
                catch { /* On very narrow Mono layouts the splitter may not yet be ready. */ }
            }
        }

        private void AdjustInputColumns()
        {
            if (inputGrid == null || inputGrid.Columns.Count == 0) return;

            // Mono WinForms throws when the grid-wide AutoSizeColumnsMode is set to Fill
            // while the first (equation label) column is Frozen. Use explicit widths instead.
            // This also behaves consistently between Microsoft's WinForms and Mono.
            inputGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;

            DataGridViewColumn labelColumn = inputGrid.Columns[0];
            labelColumn.MinimumWidth = 146;
            labelColumn.Width = 154;

            int bColumnIndex = size + 1;
            int bWidth = 88;
            int coefficientWidth;

            if (size <= 8)
            {
                int scrollbarAllowance = SystemInformation.VerticalScrollBarWidth + 12;
                int available = inputGrid.ClientSize.Width - labelColumn.Width - bWidth - scrollbarAllowance;
                // Keep readable numeric columns. If the form is narrow, the grid scrolls
                // horizontally rather than shrinking text until it becomes unreadable.
                coefficientWidth = Math.Max(76, Math.Min(170, available / Math.Max(1, size)));
            }
            else
            {
                coefficientWidth = 92;
            }

            for (int i = 1; i < inputGrid.Columns.Count; i++)
            {
                DataGridViewColumn column = inputGrid.Columns[i];
                column.MinimumWidth = i == bColumnIndex ? 78 : 76;
                column.Width = i == bColumnIndex ? bWidth : coefficientWidth;
            }
        }

        private void UpdateInputMeta()
        {
            if (inputSizeLabel != null)
                inputSizeLabel.Text = "Текущий размер: " + size + " × " + size;
        }

        private LinearSystemData ReadInputData()
        {
            if (inputGrid.IsCurrentCellDirty)
                inputGrid.CommitEdit(DataGridViewDataErrorContexts.Commit);
            inputGrid.EndEdit();
            if (size < 2 || size > 50)
                throw new InvalidOperationException("Размер системы должен находиться в диапазоне от 2 до 50.");
            if (inputGrid.Rows.Count != size || inputGrid.Columns.Count != size + 2)
                throw new InvalidOperationException("Размер таблицы входных данных повреждён. Измените размер системы через меню «Действия».");

            double[,] a = new double[size, size];
            double[] b = new double[size];
            for (int row = 0; row < size; row++)
            {
                for (int col = 0; col < size; col++)
                {
                    string text = Convert.ToString(inputGrid.Rows[row].Cells[col + 1].Value, CultureInfo.CurrentCulture);
                    double value;
                    if (!NumberParser.TryParse(text, out value))
                        throw new FormatException("Некорректное значение в строке " + (row + 1) + ", столбце A" + (col + 1) + ". Введите конечное число.");
                    a[row, col] = value;
                }
                string bText = Convert.ToString(inputGrid.Rows[row].Cells[size + 1].Value, CultureInfo.CurrentCulture);
                if (!NumberParser.TryParse(bText, out b[row]))
                    throw new FormatException("Некорректное значение B в строке " + (row + 1) + ". Введите конечное число.");
            }
            return new LinearSystemData(a, b);
        }

        private async void CalculateAll(object sender, EventArgs e)
        {
            if (isBusy) return;

            List<KeyValuePair<string, Func<LinearSystemData, SolveResult>>> selectedMethods =
                new List<KeyValuePair<string, Func<LinearSystemData, SolveResult>>>();

            if (gaussianMethodCheckBox != null && gaussianMethodCheckBox.Checked)
                selectedMethods.Add(new KeyValuePair<string, Func<LinearSystemData, SolveResult>>(
                    "метод Гаусса", LinearSystemSolver.SolveGaussian));
            if (gaussJordanMethodCheckBox != null && gaussJordanMethodCheckBox.Checked)
                selectedMethods.Add(new KeyValuePair<string, Func<LinearSystemData, SolveResult>>(
                    "метод Жордана — Гаусса", LinearSystemSolver.SolveGaussJordan));
            if (cramerMethodCheckBox != null && cramerMethodCheckBox.Checked)
                selectedMethods.Add(new KeyValuePair<string, Func<LinearSystemData, SolveResult>>(
                    "метод Крамера", LinearSystemSolver.SolveCramer));

            if (selectedMethods.Count == 0)
            {
                MessageBox.Show(this, "Выберите хотя бы один метод решения СЛАУ.",
                    "Не выбран метод", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            LinearSystemData data;
            try { data = ReadInputData(); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Проверка входных данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            SetBusy(true);
            List<SolveResult> calculated = new List<SolveResult>();
            try
            {
                // Запускаем только отмеченные методы. Каждый работает в фоне, но
                // последовательно, чтобы замеры времени не искажались конкуренцией за CPU.
                foreach (KeyValuePair<string, Func<LinearSystemData, SolveResult>> method in selectedMethods)
                {
                    statusLabel.Text = "Выполняется " + method.Key + "...";
                    SolveResult result = await Task.Run(() => method.Value(data.Clone()));
                    calculated.Add(result);
                }

                lastResults = calculated;
                DisplayResults(lastResults, size);

                int successes = lastResults.Count(r => r.Success);
                int warnings = lastResults.Count(r => r.Success && !string.IsNullOrEmpty(r.Warning));
                statusLabel.Text = "Расчёт завершён: успешно " + successes + " из " + selectedMethods.Count +
                    " выбранных методов; предупреждений " + warnings + ".";
            }
            catch (Exception ex)
            {
                statusLabel.Text = "Не удалось завершить расчёт.";
                MessageBox.Show(this, ex.Message, "Ошибка вычислений", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { SetBusy(false); }
        }

        private void DisplayResults(IList<SolveResult> results, int n)
        {
            resultsGrid.Columns.Clear();
            resultsGrid.Rows.Clear();
            AddResultColumn("Method", "Метод", 155, 1.45F);
            AddResultColumn("Time", "Время, мс", 90, 0.9F);
            AddResultColumn("Residual", "Невязка max |AX+B|", 145, 1.25F);
            AddResultColumn("Status", "Статус / диагностика", 315, 2.2F);
            for (int i = 0; i < n; i++) AddResultColumn("X" + (i + 1), "X" + (i + 1), 92, 0.95F);

            foreach (SolveResult result in results)
            {
                string status = result.Message;
                if (!string.IsNullOrEmpty(result.Warning)) status += " Предупреждение: " + result.Warning;
                List<object> values = new List<object>();
                values.Add(result.Method);
                values.Add(result.ElapsedMilliseconds.ToString("0.000000", CultureInfo.InvariantCulture));
                values.Add(result.Success ? NumberParser.Format(result.ResidualInfinityNorm) : "—");
                values.Add(status);
                for (int i = 0; i < n; i++)
                    values.Add(result.Success && result.X != null ? NumberParser.Format(result.X[i]) : "—");
                int rowIndex = resultsGrid.Rows.Add(values.ToArray());
                if (!result.Success)
                    resultsGrid.Rows[rowIndex].DefaultCellStyle.ForeColor = Color.Firebrick;
                else if (!string.IsNullOrEmpty(result.Warning))
                    resultsGrid.Rows[rowIndex].DefaultCellStyle.ForeColor = Color.FromArgb(155, 96, 22);
            }

            // Fixed widths are used instead of Fill to avoid Mono WinForms sizing
            // differences and to make the visible X-column window predictable.
            resultsGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.None;
            int methodWidth = 155;
            int timeWidth = 110;
            int residualWidth = 150;
            int xWidth = 92;
            int statusWidth = 330;

            if (n <= 5)
            {
                int usable = Math.Max(0, resultsGrid.ClientSize.Width - 22);
                int fixedWithoutStatus = methodWidth + timeWidth + residualWidth + n * xWidth;
                statusWidth = Math.Max(280, Math.Min(560, usable - fixedWithoutStatus));
            }

            foreach (DataGridViewColumn column in resultsGrid.Columns)
            {
                if (column.Name == "Method") column.Width = methodWidth;
                else if (column.Name == "Time") column.Width = timeWidth;
                else if (column.Name == "Residual") column.Width = residualWidth;
                else if (column.Name == "Status") column.Width = statusWidth;
                else column.Width = xWidth;
            }

            // First four service columns remain visible while the external bar
            // switches the visible window of X1...XN columns.
            for (int i = 0; i < Math.Min(4, resultsGrid.Columns.Count); i++)
                resultsGrid.Columns[i].Frozen = true;

            resultsGrid.Visible = true;
            resultsPlaceholder.Visible = false;
            if (resultsHorizontalScrollBar != null) resultsHorizontalScrollBar.Value = 0;
            int successes = results.Count(r => r.Success);
            int warnings = results.Count(r => r.Success && !string.IsNullOrEmpty(r.Warning));
            resultsSummaryLabel.Text = "Рассчитано методов: " + results.Count + "; успешно: " + successes +
                "; предупреждений: " + warnings + ". Невязка = max |A·X+B|.";
            UpdateResultsHorizontalScroll();
        }

        private void UpdateResultsHorizontalScroll()
        {
            if (resultsGrid == null || resultsHorizontalScrollBar == null || resultsGrid.Columns.Count < 5)
                return;

            const int firstVectorColumn = 4;
            const int vectorColumnWidth = 92;
            int serviceWidth = 0;
            for (int i = 0; i < Math.Min(firstVectorColumn, resultsGrid.Columns.Count); i++)
                serviceWidth += resultsGrid.Columns[i].Width;

            int vectorCount = resultsGrid.Columns.Count - firstVectorColumn;
            int availableWidth = Math.Max(vectorColumnWidth,
                resultsGrid.ClientSize.Width - serviceWidth - SystemInformation.VerticalScrollBarWidth - 8);
            visibleVectorColumnCount = Math.Max(1, availableWidth / vectorColumnWidth);
            visibleVectorColumnCount = Math.Min(vectorCount, visibleVectorColumnCount);
            int maxOffset = Math.Max(0, vectorCount - visibleVectorColumnCount);
            int previousValue = resultsHorizontalScrollBar.Value;

            updatingResultsScroll = true;
            try
            {
                resultsHorizontalScrollBar.Minimum = 0;
                resultsHorizontalScrollBar.SmallChange = 1;
                resultsHorizontalScrollBar.LargeChange = Math.Max(1, visibleVectorColumnCount);
                // WinForms ScrollBar's effective maximum equals Maximum-LargeChange+1.
                resultsHorizontalScrollBar.Maximum = maxOffset + resultsHorizontalScrollBar.LargeChange - 1;
                resultsHorizontalScrollBar.Value = Math.Min(previousValue, maxOffset);
                resultsHorizontalScrollBar.Enabled = resultsGrid.Visible && maxOffset > 0;
                resultsHorizontalScrollBar.Visible = true;
                ApplyVisibleVectorColumns();
            }
            finally { updatingResultsScroll = false; }
        }

        private void OnResultsHorizontalScrollChanged(object sender, EventArgs e)
        {
            if (updatingResultsScroll) return;
            ApplyVisibleVectorColumns();
        }

        private void ApplyVisibleVectorColumns()
        {
            if (resultsGrid == null || resultsHorizontalScrollBar == null || resultsGrid.Columns.Count <= 4)
                return;

            int firstVisible = 4 + resultsHorizontalScrollBar.Value;
            int lastVisibleExclusive = firstVisible + visibleVectorColumnCount;
            for (int i = 4; i < resultsGrid.Columns.Count; i++)
            {
                bool shouldBeVisible = i >= firstVisible && i < lastVisibleExclusive;
                if (resultsGrid.Columns[i].Visible != shouldBeVisible)
                    resultsGrid.Columns[i].Visible = shouldBeVisible;
            }
        }

        private void AddResultColumn(string name, string header, int width, float fillWeight)
        {
            DataGridViewTextBoxColumn column = new DataGridViewTextBoxColumn();
            column.Name = name;
            column.HeaderText = header;
            column.Width = width;
            column.MinimumWidth = Math.Min(width, 70);
            column.FillWeight = fillWeight;
            column.ReadOnly = true;
            column.SortMode = DataGridViewColumnSortMode.NotSortable;
            column.DefaultCellStyle.Alignment = name.StartsWith("X", StringComparison.Ordinal) || name == "Time" || name == "Residual"
                ? DataGridViewContentAlignment.MiddleRight : DataGridViewContentAlignment.MiddleLeft;
            if (name == "Status") column.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            resultsGrid.Columns.Add(column);
        }

        private void GenerateSystem(object sender, EventArgs e)
        {
            using (GenerationForm dialog = new GenerationForm(size))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK || dialog.Options == null) return;
                GenerationOptions options = dialog.Options;
                Random random = new Random();
                int n = options.Size;
                double[,] a = new double[n, n];
                double[] b = new double[n];
                for (int row = 0; row < n; row++)
                {
                    double offDiagonalSum = 0.0;
                    for (int col = 0; col < n; col++)
                    {
                        if (row == col) continue;
                        int value = random.Next(options.Minimum, options.Maximum + 1);
                        a[row, col] = value;
                        offDiagonalSum += Math.Abs(value);
                    }
                    int diagonalValue = random.Next(options.Minimum, options.Maximum + 1);
                    if (options.DiagonalDominance)
                    {
                        double sign = diagonalValue < 0 ? -1.0 : 1.0;
                        a[row, row] = sign * (offDiagonalSum + Math.Abs(diagonalValue) + 1.0);
                    }
                    else a[row, row] = diagonalValue;
                    b[row] = random.Next(options.Minimum, options.Maximum + 1);
                }
                SetInputData(new LinearSystemData(a, b));
                statusLabel.Text = "Сгенерирована система " + n + "×" + n + (options.DiagonalDominance ? " с диагональным преобладанием." : ". Возможны вырожденные системы.");
            }
        }

        private void ChangeSize(object sender, EventArgs e)
        {
            using (TextInputDialog dialog = new TextInputDialog("Размер системы", "Введите размер матрицы N (от 2 до 50):", size.ToString(CultureInfo.InvariantCulture)))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                int newSize;
                if (!int.TryParse(dialog.ValueText, NumberStyles.Integer, CultureInfo.InvariantCulture, out newSize) || newSize < 2 || newSize > 50)
                {
                    MessageBox.Show(this, "Размер N должен быть целым числом от 2 до 50.", "Некорректный размер", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                double[,] a = new double[newSize, newSize];
                double[] b = new double[newSize];
                SetInputData(new LinearSystemData(a, b));
                statusLabel.Text = "Создана заготовка " + newSize + "×" + newSize + ". Заполните матрицу A и вектор B.";
            }
        }

        private void ClearData(object sender, EventArgs e)
        {
            // Clearing returns the editor to the same clean 2x2 state used by a new session.
            // Cells remain empty (not zero), so Calculate can clearly report missing input.
            SetEmptyInputData(2);
            statusLabel.Text = "Данные очищены. Создана пустая система 2×2. Заполните матрицу A и вектор B.";
        }

        private async void ImportFile(object sender, EventArgs e)
        {
            using (OpenFileDialog dialog = new OpenFileDialog())
            {
                dialog.Title = "Загрузка системы из файла";
                dialog.Filter = "Таблицы Excel (*.xlsx)|*.xlsx|CSV (*.csv)|*.csv|TSV (*.tsv;*.txt)|*.tsv;*.txt|Все файлы (*.*)|*.*";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    SetBusy(true);
                    LinearSystemData data;
                    string extension = Path.GetExtension(dialog.FileName).ToLowerInvariant();
                    if (extension == ".xlsx") data = await Task.Run(() => SpreadsheetExchange.ImportXlsx(dialog.FileName));
                    else data = await Task.Run(() => SpreadsheetExchange.ImportCsv(dialog.FileName));
                    SetInputData(data);
                    statusLabel.Text = "Загружена система " + data.Size + "×" + data.Size + " из " + Path.GetFileName(dialog.FileName) + ".";
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Не удалось загрузить таблицу.\r\n\r\n" + ex.Message, "Ошибка импорта", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally { SetBusy(false); }
            }
        }

        private async void ImportGoogle(object sender, EventArgs e)
        {
            using (TextInputDialog dialog = new TextInputDialog("Импорт из Google Sheets", "Вставьте ссылку на публичную Google-таблицу. Лист должен содержать N строк и N+1 столбцов:", string.Empty))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    SetBusy(true);
                    statusLabel.Text = "Загрузка публичной Google-таблицы...";
                    LinearSystemData data = await Task.Run(() => SpreadsheetExchange.ImportGoogleSheet(dialog.ValueText));
                    SetInputData(data);
                    statusLabel.Text = "Система " + data.Size + "×" + data.Size + " загружена из Google Sheets.";
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Не удалось загрузить Google Sheets.\r\n\r\n" + ex.Message, "Ошибка импорта", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally { SetBusy(false); }
            }
        }

        private bool ConfirmExportWithoutSolution()
        {
            if (lastResults != null) return true;
            return MessageBox.Show(this,
                "Для текущих коэффициентов вектор X ещё не рассчитан. Экспортировать матрицу A и вектор B, оставив вектор X с пометкой «Не рассчитано»?",
                "Решение ещё не рассчитано", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes;
        }

        private void ExportExcel(object sender, EventArgs e)
        {
            LinearSystemData data;
            try { data = ReadInputData(); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Проверка данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!ConfirmExportWithoutSolution()) return;

            using (SaveFileDialog dialog = new SaveFileDialog())
            {
                dialog.Title = "Экспорт матрицы и векторов в Excel";
                dialog.Filter = "Книга Excel (*.xlsx)|*.xlsx";
                dialog.FileName = "SLAU_results.xlsx";
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    SpreadsheetExchange.ExportXlsx(dialog.FileName, data, lastResults);
                    statusLabel.Text = "Экспортировано в " + Path.GetFileName(dialog.FileName) + ".";
                    MessageBox.Show(this, "Книга Excel создана. Листы: Input A+B, Matrix A, Vector B и Vector X.", "Экспорт завершён", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, "Ошибка экспорта", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private async void ExportGoogle(object sender, EventArgs e)
        {
            LinearSystemData data;
            try { data = ReadInputData(); }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, "Проверка данных", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (!ConfirmExportWithoutSolution()) return;

            using (GoogleExportDialog dialog = new GoogleExportDialog())
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    SetBusy(true);
                    statusLabel.Text = "Создание Google-таблицы...";
                    string url = await Task.Run(() => SpreadsheetExchange.ExportToGoogleSheets(dialog.Endpoint, dialog.Token, data, lastResults));
                    statusLabel.Text = "Google-таблица создана.";
                    MessageBox.Show(this, "Google-таблица создана:\r\n" + url, "Экспорт завершён", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Не удалось экспортировать данные.\r\n\r\n" + ex.Message, "Ошибка экспорта", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                finally { SetBusy(false); }
            }
        }

        private void SetBusy(bool busy)
        {
            isBusy = busy;
            calculateMenuItem.Enabled = !busy;
            generateMenuItem.Enabled = !busy;
            clearMenuItem.Enabled = !busy;
            resizeMenuItem.Enabled = !busy;
            importExcelMenuItem.Enabled = !busy;
            importGoogleMenuItem.Enabled = !busy;
            exportExcelMenuItem.Enabled = !busy;
            exportGoogleMenuItem.Enabled = !busy;
            inputGrid.ReadOnly = busy;
            if (gaussianMethodCheckBox != null) gaussianMethodCheckBox.Enabled = !busy;
            if (gaussJordanMethodCheckBox != null) gaussJordanMethodCheckBox.Enabled = !busy;
            if (cramerMethodCheckBox != null) cramerMethodCheckBox.Enabled = !busy;
            UseWaitCursor = busy;
        }

        private void ClearResults()
        {
            lastResults = null;
            if (resultsGrid != null)
            {
                resultsGrid.Columns.Clear();
                resultsGrid.Rows.Clear();
                resultsGrid.Visible = false;
            }
            if (resultsHorizontalScrollBar != null)
            {
                resultsHorizontalScrollBar.Value = 0;
                resultsHorizontalScrollBar.LargeChange = 1;
                resultsHorizontalScrollBar.Maximum = 0;
                resultsHorizontalScrollBar.Enabled = false;
                resultsHorizontalScrollBar.Visible = true;
            }
            if (resultsPlaceholder != null) resultsPlaceholder.Visible = true;
            if (resultsSummaryLabel != null)
                resultsSummaryLabel.Text = "Невязка = max |A·X+B|. Чем меньше значение, тем точнее выполняется исходная система.";
        }

        private void OnInputChanged(object sender, DataGridViewCellEventArgs e)
        {
            if (!isLoadingData && e.RowIndex >= 0) ClearResults();
        }

        private void OnInputChangedRows(object sender, DataGridViewRowsRemovedEventArgs e)
        {
            if (!isLoadingData) ClearResults();
        }

        private void OnInputEndEdit(object sender, DataGridViewCellEventArgs e)
        {
            if (!isLoadingData && e.RowIndex >= 0) ClearResults();
        }

        private void OnMainFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!isBusy) return;
            e.Cancel = true;
            statusLabel.Text = "Дождитесь завершения текущей операции перед закрытием приложения.";
        }

        private void ShowAbout(object sender, EventArgs e)
        {
            MessageBox.Show(this,
                "Методы решения систем линейных алгебраических уравнений\r\n\r\n" +
                "Решается система A · X + B = 0 тремя методами:\r\n" +
                "• Гаусса;\r\n• Жордана — Гаусса;\r\n• Крамера.\r\n\r\n" +
                "Размер системы: от 2 до 50. Каждый алгоритм запускается асинхронно; выводятся время и невязка.",
                "О программе", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ShowInputHelp(object sender, EventArgs e)
        {
            MessageBox.Show(this,
                "В таблице вводится система A · X + B = 0.\r\n\r\n" +
                "Столбцы A1...AN содержат коэффициенты матрицы A. Последний столбец B содержит свободные коэффициенты со знаком, как в исходной записи.\r\n\r\n" +
                "Например: 2x + y − 5 = 0 вводится как A1=2, A2=1, B=−5.\r\n\r\n" +
                "Для CSV/TSV/XLSX и Google Sheets ожидается таблица из N строк и N+1 числовых столбцов. Первая строка заголовков допускается.",
                "Формат данных", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ShowValidationHelp(object sender, EventArgs e)
        {
            MessageBox.Show(this,
                "Ошибки ввода:\r\n" +
                "• пустая ячейка, текст вместо числа, NaN или Infinity;\r\n" +
                "• размер системы вне диапазона 2–50;\r\n" +
                "• файл с неправильным числом строк/столбцов или нечисловыми ячейками.\r\n\r\n" +
                "Ошибки решения:\r\n" +
                "• несовместная система — решений нет;\r\n" +
                "• совместная вырожденная система — решений бесконечно много, единственный X не определяется;\r\n" +
                "• численно близкая к вырожденной матрица — надёжно подтвердить единственное решение не удалось;\r\n" +
                "• det(A) равен нулю или численно мал — метод Крамера неприменим;\r\n" +
                "• переполнение промежуточных вычислений — результат не выводится.\r\n\r\n" +
                "Предупреждения:\r\n" +
                "• малый относительный ведущий элемент — результат может быть чувствителен к округлению;\r\n" +
                "• повышенная относительная невязка — найденное решение требует проверки;\r\n" +
                "• при N ≥ 25 метод Крамера может заметно уступать по времени методам исключения.\r\n\r\n" +
                "Пороговые значения — численные критерии для double, а не строгая оценка числа обусловленности.",
                "Ошибки и предупреждения", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }
}
