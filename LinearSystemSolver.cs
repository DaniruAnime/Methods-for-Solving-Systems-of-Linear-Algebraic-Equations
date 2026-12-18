using System;
using System.Diagnostics;

namespace LinearSystemsWinFormsMono
{
    public sealed class LinearSystemData
    {
        public int Size { get; private set; }
        public double[,] A { get; private set; }
        public double[] B { get; private set; }

        public LinearSystemData(double[,] matrix, double[] vector)
        {
            if (matrix == null) throw new ArgumentNullException("matrix");
            if (vector == null) throw new ArgumentNullException("vector");
            if (matrix.GetLength(0) != matrix.GetLength(1))
                throw new ArgumentException("Матрица A должна быть квадратной.");
            if (matrix.GetLength(0) != vector.Length)
                throw new ArgumentException("Размеры матрицы A и вектора B не совпадают.");
            if (vector.Length < 2 || vector.Length > 50)
                throw new ArgumentOutOfRangeException("vector", "Размер системы должен находиться в диапазоне от 2 до 50.");

            Size = vector.Length;
            A = (double[,])matrix.Clone();
            B = (double[])vector.Clone();
            for (int row = 0; row < Size; row++)
            {
                for (int col = 0; col < Size; col++)
                    if (!IsFinite(A[row, col]))
                        throw new ArgumentException("Матрица A содержит NaN или бесконечность.");
                if (!IsFinite(B[row]))
                    throw new ArgumentException("Вектор B содержит NaN или бесконечность.");
            }
        }

        public LinearSystemData Clone()
        {
            return new LinearSystemData(A, B);
        }

        private static bool IsFinite(double value)
        {
            return !double.IsNaN(value) && !double.IsInfinity(value);
        }
    }

    public sealed class SolveResult
    {
        public string Method { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; }
        public string Warning { get; set; }
        public double[] X { get; set; }
        public double ElapsedMilliseconds { get; set; }
        public double ResidualInfinityNorm { get; set; }

        public SolveResult()
        {
            Success = false;
            Message = "Решение не получено.";
            Warning = string.Empty;
            ResidualInfinityNorm = double.NaN;
        }
    }

    public static class LinearSystemSolver
    {
        private const double RankTolerance = 1e-12;
        private const double WarningPivotRatio = 1e-8;

        private sealed class CalculationOutput
        {
            public double[] X;
            public string Warning;

            public CalculationOutput(double[] x, string warning)
            {
                X = x;
                Warning = warning ?? string.Empty;
            }
        }

        private sealed class DeterminantOutput
        {
            public int Sign;
            public double LogAbsValue;
            public bool Singular;
            public double MinimumPivotRatio;
        }

        public static SolveResult SolveGaussian(LinearSystemData data)
        {
            return Measure("Гаусс", delegate { return GaussianCore(data); }, data);
        }

        public static SolveResult SolveGaussJordan(LinearSystemData data)
        {
            return Measure("Жордана — Гаусса", delegate { return GaussJordanCore(data); }, data);
        }

        public static SolveResult SolveCramer(LinearSystemData data)
        {
            return Measure("Крамера", delegate { return CramerCore(data); }, data);
        }

        private static SolveResult Measure(string method, Func<CalculationOutput> calculation, LinearSystemData data)
        {
            SolveResult result = new SolveResult();
            result.Method = method;
            Stopwatch stopwatch = Stopwatch.StartNew();
            try
            {
                CalculationOutput output = calculation();
                // Время относится только к решающему алгоритму, без общей проверки невязки.
                stopwatch.Stop();
                result.ElapsedMilliseconds = stopwatch.Elapsed.TotalMilliseconds;

                result.X = output.X;
                result.Success = true;
                result.Message = "Единственное решение найдено.";
                result.Warning = output.Warning;
                result.ResidualInfinityNorm = CalculateResidual(data, result.X);

                double backwardError = CalculateBackwardError(data, result.X, result.ResidualInfinityNorm);
                if (!double.IsNaN(backwardError) && !double.IsInfinity(backwardError) && backwardError > 1e-10)
                    AppendWarning(result, "Относительная невязка повышена; проверьте обусловленность системы.");
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.X = null;
                result.Message = ex.Message;
            }
            finally
            {
                if (stopwatch.IsRunning) stopwatch.Stop();
                if (result.ElapsedMilliseconds == 0.0)
                    result.ElapsedMilliseconds = stopwatch.Elapsed.TotalMilliseconds;
            }
            return result;
        }

        // Исходная задача A * X + B = 0 преобразуется к A * X = -B.
        private static CalculationOutput GaussianCore(LinearSystemData data)
        {
            int n = data.Size;
            double[,] augmented = CreateAugmented(data);
            int[] pivotColumns = new int[n];
            int pivotRow = 0;
            double[] rowScales = GetRowScales(data.A);
            double[] coefficientErrorScales = GetRowScales(data.A);
            double[] rhsErrorScales = GetRhsScales(data.B);
            double minimumPivotRatio = double.MaxValue;
            bool nearRankDeficient = false;

            for (int col = 0; col < n && pivotRow < n; col++)
            {
                int bestRow = pivotRow;
                double bestRatio = 0.0;
                for (int row = pivotRow; row < n; row++)
                {
                    double scale = rowScales[row];
                    double ratio = scale == 0.0 ? 0.0 : Math.Abs(augmented[row, col]) / scale;
                    if (ratio > bestRatio)
                    {
                        bestRatio = ratio;
                        bestRow = row;
                    }
                }

                if (bestRatio <= RankTolerance)
                {
                    if (bestRatio > 0.0) nearRankDeficient = true;
                    continue;
                }

                minimumPivotRatio = Math.Min(minimumPivotRatio, bestRatio);
                SwapRows(augmented, pivotRow, bestRow, n + 1);
                SwapValues(rowScales, pivotRow, bestRow);
                SwapValues(coefficientErrorScales, pivotRow, bestRow);
                SwapValues(rhsErrorScales, pivotRow, bestRow);

                double pivot = augmented[pivotRow, col];
                for (int row = pivotRow + 1; row < n; row++)
                {
                    double factor = augmented[row, col] / pivot;
                    augmented[row, col] = 0.0;
                    for (int j = col + 1; j <= n; j++)
                    {
                        augmented[row, j] -= factor * augmented[pivotRow, j];
                        EnsureFinite(augmented[row, j]);
                    }
                    coefficientErrorScales[row] += Math.Abs(factor) * coefficientErrorScales[pivotRow];
                    rhsErrorScales[row] += Math.Abs(factor) * rhsErrorScales[pivotRow];
                    EnsureFinite(coefficientErrorScales[row]);
                    EnsureFinite(rhsErrorScales[row]);
                }

                pivotColumns[pivotRow] = col;
                pivotRow++;
            }

            bool inconsistent = CheckRankAndConsistency(augmented, pivotRow, n, coefficientErrorScales, rhsErrorScales);
            if (inconsistent)
                throw new InvalidOperationException("Система несовместна: решений нет (ранг матрицы A меньше ранга расширенной матрицы).");
            if (pivotRow < n)
            {
                if (nearRankDeficient)
                    throw new InvalidOperationException("Матрица A численно близка к вырожденной. При текущем допуске нельзя надёжно определить, существует ли единственное решение; проверьте коэффициенты и их точность.");
                throw new InvalidOperationException("Система имеет бесконечно много решений: единственный вектор X не определён.");
            }

            double[] x = new double[n];
            for (int row = n - 1; row >= 0; row--)
            {
                int col = pivotColumns[row];
                double value = augmented[row, n];
                for (int j = col + 1; j < n; j++)
                    value -= augmented[row, j] * x[j];
                double pivot = augmented[row, col];
                if (Math.Abs(pivot) <= RankTolerance * Math.Max(rowScales[row], double.Epsilon))
                    throw new InvalidOperationException("Ведущий элемент слишком мал относительно строки. Система может быть плохо обусловлена.");
                x[col] = value / pivot;
                EnsureFinite(x[col]);
            }
            return new CalculationOutput(x, BuildPivotWarning(minimumPivotRatio));
        }

        private static CalculationOutput GaussJordanCore(LinearSystemData data)
        {
            int n = data.Size;
            double[,] augmented = CreateAugmented(data);
            int[] pivotColumns = new int[n];
            int pivotRow = 0;
            double[] rowScales = GetRowScales(data.A);
            double[] coefficientErrorScales = GetRowScales(data.A);
            double[] rhsErrorScales = GetRhsScales(data.B);
            double minimumPivotRatio = double.MaxValue;
            bool nearRankDeficient = false;

            for (int col = 0; col < n && pivotRow < n; col++)
            {
                int bestRow = pivotRow;
                double bestRatio = 0.0;
                for (int row = pivotRow; row < n; row++)
                {
                    double scale = rowScales[row];
                    double ratio = scale == 0.0 ? 0.0 : Math.Abs(augmented[row, col]) / scale;
                    if (ratio > bestRatio)
                    {
                        bestRatio = ratio;
                        bestRow = row;
                    }
                }

                if (bestRatio <= RankTolerance)
                {
                    if (bestRatio > 0.0) nearRankDeficient = true;
                    continue;
                }

                minimumPivotRatio = Math.Min(minimumPivotRatio, bestRatio);
                SwapRows(augmented, pivotRow, bestRow, n + 1);
                SwapValues(rowScales, pivotRow, bestRow);
                SwapValues(coefficientErrorScales, pivotRow, bestRow);
                SwapValues(rhsErrorScales, pivotRow, bestRow);

                double pivot = augmented[pivotRow, col];
                for (int j = col; j <= n; j++)
                {
                    augmented[pivotRow, j] /= pivot;
                    EnsureFinite(augmented[pivotRow, j]);
                }
                coefficientErrorScales[pivotRow] /= Math.Abs(pivot);
                rhsErrorScales[pivotRow] /= Math.Abs(pivot);
                EnsureFinite(coefficientErrorScales[pivotRow]);
                EnsureFinite(rhsErrorScales[pivotRow]);

                for (int row = 0; row < n; row++)
                {
                    if (row == pivotRow) continue;
                    double factor = augmented[row, col];
                    if (factor == 0.0) continue;
                    augmented[row, col] = 0.0;
                    for (int j = col + 1; j <= n; j++)
                    {
                        augmented[row, j] -= factor * augmented[pivotRow, j];
                        EnsureFinite(augmented[row, j]);
                    }
                    coefficientErrorScales[row] += Math.Abs(factor) * coefficientErrorScales[pivotRow];
                    rhsErrorScales[row] += Math.Abs(factor) * rhsErrorScales[pivotRow];
                    EnsureFinite(coefficientErrorScales[row]);
                    EnsureFinite(rhsErrorScales[row]);
                }

                pivotColumns[pivotRow] = col;
                pivotRow++;
            }

            bool inconsistent = CheckRankAndConsistency(augmented, pivotRow, n, coefficientErrorScales, rhsErrorScales);
            if (inconsistent)
                throw new InvalidOperationException("Система несовместна: решений нет (ранг матрицы A меньше ранга расширенной матрицы).");
            if (pivotRow < n)
            {
                if (nearRankDeficient)
                    throw new InvalidOperationException("Матрица A численно близка к вырожденной. При текущем допуске нельзя надёжно определить, существует ли единственное решение; проверьте коэффициенты и их точность.");
                throw new InvalidOperationException("Система имеет бесконечно много решений: единственный вектор X не определён.");
            }

            double[] x = new double[n];
            for (int row = 0; row < n; row++)
            {
                x[pivotColumns[row]] = augmented[row, n];
                EnsureFinite(x[pivotColumns[row]]);
            }
            return new CalculationOutput(x, BuildPivotWarning(minimumPivotRatio));
        }

        private static CalculationOutput CramerCore(LinearSystemData data)
        {
            int n = data.Size;
            DeterminantOutput denominator = Determinant(data.A, RankTolerance);
            if (denominator.Singular)
                throw new InvalidOperationException("Определитель матрицы A равен нулю или численно близок к нулю. Метод Крамера применим только при det(A) ≠ 0; используйте методы Гаусса для классификации системы.");

            double[] rhs = new double[n];
            for (int i = 0; i < n; i++) rhs[i] = -data.B[i];

            double[] x = new double[n];
            string warning = BuildPivotWarning(denominator.MinimumPivotRatio);
            double minimumLog = Math.Log(double.Epsilon);
            double maximumLog = Math.Log(double.MaxValue);
            for (int col = 0; col < n; col++)
            {
                double[,] replaced = (double[,])data.A.Clone();
                for (int row = 0; row < n; row++) replaced[row, col] = rhs[row];
                DeterminantOutput numerator = Determinant(replaced, 0.0);

                if (numerator.Singular)
                {
                    x[col] = 0.0;
                    continue;
                }

                // Отношение определителей вычисляется через логарифмы, чтобы избежать
                // переполнения/обнуления промежуточных det(A_i) и det(A).
                double logRatio = numerator.LogAbsValue - denominator.LogAbsValue;
                if (logRatio < minimumLog)
                {
                    x[col] = 0.0;
                    AppendWarningText(ref warning,
                        "Компонента X" + (col + 1) + " меньше минимального положительного значения типа double и округлена до нуля.");
                    continue;
                }
                if (logRatio > maximumLog)
                    throw new ArithmeticException("Компонента X" + (col + 1) + " выходит за диапазон представимых значений double.");

                double magnitude = Math.Exp(logRatio);
                x[col] = numerator.Sign * denominator.Sign * magnitude;
                EnsureFinite(x[col]);
            }

            if (n >= 25)
                AppendWarningText(ref warning, "Для N ≥ 25 метод Крамера может заметно уступать по времени методам исключения.");
            return new CalculationOutput(x, warning);
        }

        private static DeterminantOutput Determinant(double[,] matrix, double pivotTolerance)
        {
            int n = matrix.GetLength(0);
            double[,] work = (double[,])matrix.Clone();
            double[] rowScales = GetRowScales(matrix);
            double logAbsValue = 0.0;
            int sign = 1;
            double minimumPivotRatio = double.MaxValue;

            // Нормируем каждую строку отдельно. Это не меняет отношение
            // определителей в правиле Крамера, но уменьшает риск overflow/underflow.
            for (int row = 0; row < n; row++)
            {
                double scale = rowScales[row];
                if (scale == 0.0)
                    return new DeterminantOutput { Sign = 0, LogAbsValue = double.NegativeInfinity, Singular = true, MinimumPivotRatio = 0.0 };

                logAbsValue += Math.Log(scale);
                for (int col = 0; col < n; col++)
                {
                    work[row, col] /= scale;
                    EnsureFinite(work[row, col]);
                }
            }

            // Частичный выбор ведущего элемента для нормированных строк.
            for (int col = 0; col < n; col++)
            {
                int pivotRow = col;
                double bestPivot = 0.0;
                for (int row = col; row < n; row++)
                {
                    double candidate = Math.Abs(work[row, col]);
                    if (candidate > bestPivot)
                    {
                        bestPivot = candidate;
                        pivotRow = row;
                    }
                }

                if (bestPivot <= pivotTolerance)
                    return new DeterminantOutput { Sign = 0, LogAbsValue = double.NegativeInfinity, Singular = true, MinimumPivotRatio = 0.0 };

                minimumPivotRatio = Math.Min(minimumPivotRatio, bestPivot);
                if (pivotRow != col)
                {
                    SwapRows(work, pivotRow, col, n);
                    sign = -sign;
                }

                double pivot = work[col, col];
                if (pivot < 0.0) sign = -sign;
                logAbsValue += Math.Log(Math.Abs(pivot));
                for (int row = col + 1; row < n; row++)
                {
                    double factor = work[row, col] / pivot;
                    work[row, col] = 0.0;
                    for (int j = col + 1; j < n; j++)
                    {
                        work[row, j] -= factor * work[col, j];
                        EnsureFinite(work[row, j]);
                    }
                }
            }

            if (double.IsNaN(logAbsValue) || double.IsInfinity(logAbsValue))
                throw new ArithmeticException("Не удалось устойчиво вычислить определитель из-за масштаба коэффициентов.");

            return new DeterminantOutput
            {
                Sign = sign,
                LogAbsValue = logAbsValue,
                Singular = false,
                MinimumPivotRatio = minimumPivotRatio
            };
        }

        private static double[,] CreateAugmented(LinearSystemData data)
        {
            int n = data.Size;
            double[,] augmented = new double[n, n + 1];
            for (int row = 0; row < n; row++)
            {
                for (int col = 0; col < n; col++) augmented[row, col] = data.A[row, col];
                augmented[row, n] = -data.B[row];
            }
            return augmented;
        }

        private static double[] GetRowScales(double[,] matrix)
        {
            int rows = matrix.GetLength(0);
            int cols = matrix.GetLength(1);
            double[] scales = new double[rows];
            for (int row = 0; row < rows; row++)
            {
                double max = 0.0;
                for (int col = 0; col < cols; col++) max = Math.Max(max, Math.Abs(matrix[row, col]));
                scales[row] = max;
            }
            return scales;
        }

        private static double[] GetRhsScales(double[] rhs)
        {
            double[] scales = new double[rhs.Length];
            for (int i = 0; i < rhs.Length; i++) scales[i] = Math.Abs(rhs[i]);
            return scales;
        }

        private static bool CheckRankAndConsistency(double[,] augmented, int rank, int n,
            double[] coefficientErrorScales, double[] rhsErrorScales)
        {
            for (int row = rank; row < n; row++)
            {
                double rowMax = 0.0;
                for (int col = 0; col < n; col++) rowMax = Math.Max(rowMax, Math.Abs(augmented[row, col]));
                double rhs = Math.Abs(augmented[row, n]);
                double coefficientTolerance = RankTolerance * Math.Max(coefficientErrorScales[row], double.Epsilon);
                double rhsTolerance = RankTolerance * Math.Max(rhsErrorScales[row], double.Epsilon);
                if (rowMax <= coefficientTolerance && rhs > rhsTolerance) return true;
            }
            return false;
        }

        private static double CalculateResidual(LinearSystemData data, double[] x)
        {
            double max = 0.0;
            for (int row = 0; row < data.Size; row++)
            {
                double value = data.B[row];
                for (int col = 0; col < data.Size; col++) value += data.A[row, col] * x[col];
                EnsureFinite(value);
                max = Math.Max(max, Math.Abs(value));
            }
            return max;
        }

        private static double CalculateBackwardError(LinearSystemData data, double[] x, double residual)
        {
            double matrixNorm = 0.0;
            for (int row = 0; row < data.Size; row++)
            {
                double rowSum = 0.0;
                for (int col = 0; col < data.Size; col++) rowSum += Math.Abs(data.A[row, col]);
                matrixNorm = Math.Max(matrixNorm, rowSum);
            }
            double xNorm = 0.0;
            double bNorm = 0.0;
            for (int i = 0; i < data.Size; i++)
            {
                xNorm = Math.Max(xNorm, Math.Abs(x[i]));
                bNorm = Math.Max(bNorm, Math.Abs(data.B[i]));
            }
            double denominator = matrixNorm * xNorm + bNorm;
            if (double.IsInfinity(denominator) || double.IsNaN(denominator)) return double.NaN;
            return residual / Math.Max(denominator, double.Epsilon);
        }

        private static string BuildPivotWarning(double minimumRatio)
        {
            if (minimumRatio != double.MaxValue && minimumRatio < WarningPivotRatio)
                return "Обнаружен малый относительный ведущий элемент. Результат чувствителен к округлению; проверьте обусловленность системы.";
            return string.Empty;
        }

        private static void AppendWarning(SolveResult result, string warning)
        {
            string current = result.Warning;
            AppendWarningText(ref current, warning);
            result.Warning = current;
        }

        private static void AppendWarningText(ref string current, string warning)
        {
            if (string.IsNullOrEmpty(warning)) return;
            if (string.IsNullOrEmpty(current)) current = warning;
            else if (current.IndexOf(warning, StringComparison.Ordinal) < 0) current += " " + warning;
        }

        private static void SwapRows(double[,] matrix, int first, int second, int columns)
        {
            if (first == second) return;
            for (int col = 0; col < columns; col++)
            {
                double temp = matrix[first, col];
                matrix[first, col] = matrix[second, col];
                matrix[second, col] = temp;
            }
        }

        private static void SwapValues(double[] values, int first, int second)
        {
            if (first == second) return;
            double temp = values[first];
            values[first] = values[second];
            values[second] = temp;
        }

        private static void EnsureFinite(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
                throw new ArithmeticException("Во время вычислений возникло переполнение или некорректное числовое значение. Проверьте масштаб коэффициентов и обусловленность системы.");
        }
    }
}
