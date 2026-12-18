using System;
using System.IO;
using System.Text;

namespace LinearSystemsWinFormsMono
{
    public static class SelfTests
    {
        public static int Run()
        {
            int failures = 0;
            failures += TestKnownSystem();
            failures += TestSignConvention();
            failures += TestSingularSystem();
            failures += TestRowPivoting();
            failures += TestInconsistentSystem();
            failures += TestScaledSystem();
            failures += TestNearSingularWarning();
            failures += TestMaximumSizeSystem();
            failures += TestCramerDeterminantScaling();
            failures += TestCsvDecimalComma();
            failures += TestCsvDecimalDot();
            Console.WriteLine(failures == 0 ? "SELF-TEST: все проверки пройдены." : "SELF-TEST: ошибок: " + failures);
            return failures;
        }

        private static int TestKnownSystem()
        {
            // 2x + y - 5 = 0; x + 3y - 6 = 0 => X=(1.8; 1.4).
            LinearSystemData data = new LinearSystemData(new double[,] { { 2, 1 }, { 1, 3 } }, new double[] { -5, -6 });
            return CheckAllMethods("Известная система 2×2", data, new double[] { 1.8, 1.4 }, 1e-9);
        }

        private static int TestSignConvention()
        {
            // A * X + B = 0; при A=diag(2,4) и B=(-8,-12) ожидается X=(4,3).
            LinearSystemData data = new LinearSystemData(new double[,] { { 2, 0 }, { 0, 4 } }, new double[] { -8, -12 });
            return CheckAllMethods("Знак B в A·X+B=0", data, new double[] { 4, 3 }, 1e-10);
        }

        private static int TestRowPivoting()
        {
            // Нулевой первый элемент требует перестановки строк.
            LinearSystemData data = new LinearSystemData(new double[,] { { 0, 2 }, { 1, 1 } }, new double[] { -4, -3 });
            return CheckAllMethods("Перестановка строк", data, new double[] { 1, 2 }, 1e-10);
        }

        private static int TestScaledSystem()
        {
            // Разные масштабы строк: решение должно оставаться X=(2,-3).
            LinearSystemData data = new LinearSystemData(
                new double[,] { { 1e-150, 0 }, { 0, 2e150 } },
                new double[] { -2e-150, 6e150 });
            return CheckAllMethods("Система с разными масштабами коэффициентов", data, new double[] { 2, -3 }, 1e-9);
        }

        private static int TestNearSingularWarning()
        {
            // Матрица обратима, но близка к вырожденной; ожидается решение с предупреждением.
            double delta = 1e-10;
            LinearSystemData data = new LinearSystemData(
                new double[,] { { 1, 1 }, { 1, 1 + delta } },
                new double[] { -2, -(2 + delta) });
            SolveResult[] results = GetAll(data);
            int failures = 0;
            for (int i = 0; i < results.Length; i++)
            {
                bool ok = results[i].Success &&
                    Math.Abs(results[i].X[0] - 1.0) < 1e-5 &&
                    Math.Abs(results[i].X[1] - 1.0) < 1e-5 &&
                    !string.IsNullOrEmpty(results[i].Warning);
                Print("Предупреждение для близкой к вырожденной матрицы / " + results[i].Method, ok, results[i].Warning);
                if (!ok) failures++;
            }
            return failures;
        }

        private static int TestMaximumSizeSystem()
        {
            const int n = 50;
            double[,] a = new double[n, n];
            double[] b = new double[n];
            double[] expected = new double[n];
            for (int i = 0; i < n; i++)
            {
                a[i, i] = 4.0;
                if (i > 0) a[i, i - 1] = -1.0;
                if (i + 1 < n) a[i, i + 1] = -1.0;
                expected[i] = (i % 7) - 3.0;
            }
            for (int row = 0; row < n; row++)
            {
                double sum = 0.0;
                for (int col = 0; col < n; col++) sum += a[row, col] * expected[col];
                b[row] = -sum;
            }
            LinearSystemData data = new LinearSystemData(a, b);
            SolveResult gaussian = LinearSystemSolver.SolveGaussian(data);
            SolveResult jordan = LinearSystemSolver.SolveGaussJordan(data);
            SolveResult cramer = LinearSystemSolver.SolveCramer(data);
            bool ok = gaussian.Success && jordan.Success && cramer.Success;
            if (ok)
            {
                for (int i = 0; i < n; i++)
                {
                    if (Math.Abs(gaussian.X[i] - expected[i]) > 1e-8 ||
                        Math.Abs(jordan.X[i] - expected[i]) > 1e-8 ||
                        Math.Abs(cramer.X[i] - expected[i]) > 1e-8)
                    {
                        ok = false;
                        break;
                    }
                }
            }
            Print("Система максимального размера N=50 (все три метода)", ok, "Проверено восстановление заранее заданного решения.");
            return ok ? 0 : 1;
        }

        private static int TestSingularSystem()
        {
            // Совместная вырожденная система: решений бесконечно много.
            LinearSystemData data = new LinearSystemData(new double[,] { { 1, 2 }, { 2, 4 } }, new double[] { -3, -6 });
            SolveResult[] results = GetAll(data);
            int failures = 0;
            for (int i = 0; i < results.Length; i++)
            {
                bool ok = !results[i].Success;
                if (i < 2) ok = ok && results[i].Message.IndexOf("бесконечно", StringComparison.OrdinalIgnoreCase) >= 0;
                else ok = ok && results[i].Message.IndexOf("определитель", StringComparison.OrdinalIgnoreCase) >= 0;
                Print("Вырожденная совместная система / " + results[i].Method, ok, results[i].Message);
                if (!ok) failures++;
            }
            return failures;
        }

        private static int TestInconsistentSystem()
        {
            // Пропорциональные левые части, но разные правые части: решений нет.
            LinearSystemData data = new LinearSystemData(new double[,] { { 1, 2 }, { 2, 4 } }, new double[] { -3, -7 });
            SolveResult gaussian = LinearSystemSolver.SolveGaussian(data);
            SolveResult jordan = LinearSystemSolver.SolveGaussJordan(data);
            SolveResult cramer = LinearSystemSolver.SolveCramer(data);
            bool ok = !gaussian.Success && !jordan.Success && !cramer.Success &&
                gaussian.Message.IndexOf("несовмест", StringComparison.OrdinalIgnoreCase) >= 0 &&
                jordan.Message.IndexOf("несовмест", StringComparison.OrdinalIgnoreCase) >= 0 &&
                cramer.Message.IndexOf("определитель", StringComparison.OrdinalIgnoreCase) >= 0;
            Print("Несовместная система", ok, "Ожидается сообщение об отсутствии решений.");
            return ok ? 0 : 1;
        }


        private static int TestCramerDeterminantScaling()
        {
            // det(A) = 2e-400 и 2e400 соответственно: обычное перемножение
            // ведущих элементов double обнуляет первый и переполняет второй.
            LinearSystemData tiny = new LinearSystemData(
                new double[,] { { 1e-200, 0.0 }, { 0.0, 2e-200 } },
                new double[] { -1e-200, -4e-200 });
            LinearSystemData huge = new LinearSystemData(
                new double[,] { { 1e200, 0.0 }, { 0.0, 2e200 } },
                new double[] { -1e200, -4e200 });

            SolveResult tinyResult = LinearSystemSolver.SolveCramer(tiny);
            SolveResult hugeResult = LinearSystemSolver.SolveCramer(huge);
            bool tinyOk = tinyResult.Success && Math.Abs(tinyResult.X[0] - 1.0) < 1e-10 &&
                Math.Abs(tinyResult.X[1] - 2.0) < 1e-10 && tinyResult.ResidualInfinityNorm <= 1e-210;
            bool hugeOk = hugeResult.Success && Math.Abs(hugeResult.X[0] - 1.0) < 1e-10 &&
                Math.Abs(hugeResult.X[1] - 2.0) < 1e-10 && hugeResult.ResidualInfinityNorm <= 1e190;
            Print("Крамер: масштабирование определителей (underflow)", tinyOk, tinyResult.Message);
            Print("Крамер: масштабирование определителей (overflow)", hugeOk, hugeResult.Message);
            return (tinyOk ? 0 : 1) + (hugeOk ? 0 : 1);
        }

        private static int TestCsvDecimalComma()
        {
            string csv = "A1;A2;B\r\n1,5;2,5;-5,0\r\n3,5;4,5;-6,0\r\n";
            return CheckCsvImport("CSV: десятичная запятая и разделитель ';'", csv,
                new double[,] { { 1.5, 2.5 }, { 3.5, 4.5 } }, new double[] { -5.0, -6.0 });
        }

        private static int TestCsvDecimalDot()
        {
            string csv = "A1,A2,B\n1.5,2.5,-5.0\n3.5,4.5,-6.0\n";
            return CheckCsvImport("CSV: десятичная точка и разделитель ','", csv,
                new double[,] { { 1.5, 2.5 }, { 3.5, 4.5 } }, new double[] { -5.0, -6.0 });
        }

        private static int CheckCsvImport(string name, string csv, double[,] expectedA, double[] expectedB)
        {
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllText(path, csv, new UTF8Encoding(false));
                LinearSystemData imported = SpreadsheetExchange.ImportCsv(path);
                bool ok = imported.Size == expectedB.Length;
                if (ok)
                {
                    for (int row = 0; row < imported.Size; row++)
                    {
                        if (Math.Abs(imported.B[row] - expectedB[row]) > 1e-12) ok = false;
                        for (int col = 0; col < imported.Size; col++)
                            if (Math.Abs(imported.A[row, col] - expectedA[row, col]) > 1e-12) ok = false;
                    }
                }
                Print(name, ok, ok ? "Матрица A и вектор B импортированы корректно." : "Импортированные значения не совпали с ожидаемыми.");
                return ok ? 0 : 1;
            }
            catch (Exception ex)
            {
                Print(name, false, ex.Message);
                return 1;
            }
            finally
            {
                try { if (File.Exists(path)) File.Delete(path); }
                catch { }
            }
        }

        private static int CheckAllMethods(string name, LinearSystemData data, double[] expected, double tolerance)
        {
            SolveResult[] results = GetAll(data);
            int failures = 0;
            for (int i = 0; i < results.Length; i++)
            {
                bool ok = results[i].Success && results[i].X != null && results[i].X.Length == expected.Length &&
                    results[i].ResidualInfinityNorm < tolerance;
                if (ok)
                {
                    for (int j = 0; j < expected.Length; j++)
                        if (Math.Abs(results[i].X[j] - expected[j]) > tolerance) ok = false;
                }
                Print(name + " / " + results[i].Method, ok, results[i].Message);
                if (!ok) failures++;
            }
            return failures;
        }

        private static SolveResult[] GetAll(LinearSystemData data)
        {
            return new SolveResult[]
            {
                LinearSystemSolver.SolveGaussian(data.Clone()),
                LinearSystemSolver.SolveGaussJordan(data.Clone()),
                LinearSystemSolver.SolveCramer(data.Clone())
            };
        }

        private static void Print(string name, bool success, string detail)
        {
            Console.WriteLine((success ? "[OK] " : "[FAIL] ") + name + (string.IsNullOrEmpty(detail) ? string.Empty : " — " + detail));
        }
    }
}
