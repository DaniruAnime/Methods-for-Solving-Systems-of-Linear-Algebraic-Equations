using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace LinearSystemsWinFormsMono
{
    public static class SpreadsheetExchange
    {
        public static LinearSystemData ImportCsv(string path)
        {
            string text = File.ReadAllText(path, Encoding.UTF8);
            return ParseCsvMatrix(text);
        }

        public static LinearSystemData ImportGoogleSheet(string url)
        {
            string csvUrl = BuildGoogleCsvUrl(url);
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(csvUrl);
            request.Method = "GET";
            request.UserAgent = "LinearSystemsWinFormsMono/1.0";
            request.Timeout = 20000;
            request.ReadWriteTimeout = 20000;
            request.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

            string csv;
            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            using (Stream stream = response.GetResponseStream())
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
                csv = reader.ReadToEnd();

            if (csv.IndexOf("<html", StringComparison.OrdinalIgnoreCase) >= 0 ||
                csv.IndexOf("accounts.google.com", StringComparison.OrdinalIgnoreCase) >= 0)
                throw new InvalidOperationException("Google Sheets вернул HTML вместо CSV. Откройте доступ к таблице по ссылке или опубликуйте нужный лист в формате CSV.");
            return ParseCsvMatrix(csv);
        }

        private static string BuildGoogleCsvUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url))
                throw new ArgumentException("Не указана ссылка Google Sheets.");
            Uri uri;
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out uri))
                throw new ArgumentException("Некорректная ссылка.");

            if (uri.Host.IndexOf("docs.google.com", StringComparison.OrdinalIgnoreCase) < 0)
            {
                if (url.IndexOf("format=csv", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    url.IndexOf("output=csv", StringComparison.OrdinalIgnoreCase) >= 0)
                    return url;
                throw new ArgumentException("Ожидается ссылка docs.google.com/spreadsheets/... или прямая ссылка на CSV.");
            }

            Match idMatch = Regex.Match(uri.AbsolutePath, @"/spreadsheets/d/([a-zA-Z0-9_-]+)");
            if (!idMatch.Success)
                throw new ArgumentException("Не удалось определить ID Google-таблицы из ссылки.");

            string gid = "0";
            Match gidMatch = Regex.Match(uri.Query + "&" + uri.Fragment.TrimStart('#'), @"(?:\?|&)gid=([0-9]+)");
            if (gidMatch.Success) gid = gidMatch.Groups[1].Value;
            return "https://docs.google.com/spreadsheets/d/" + idMatch.Groups[1].Value + "/export?format=csv&gid=" + gid;
        }

        public static LinearSystemData ImportXlsx(string path)
        {
            using (FileStream file = File.OpenRead(path))
            using (ZipArchive archive = new ZipArchive(file, ZipArchiveMode.Read))
            {
                List<string> sharedStrings = ReadSharedStrings(archive);
                string sheetPath = FindFirstWorksheetPath(archive);
                ZipArchiveEntry sheet = archive.GetEntry(sheetPath);
                if (sheet == null) throw new InvalidDataException("В XLSX не найден первый лист.");
                XDocument document;
                using (Stream input = sheet.Open()) document = XDocument.Load(input);
                XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

                SortedDictionary<int, SortedDictionary<int, string>> rows = new SortedDictionary<int, SortedDictionary<int, string>>();
                foreach (XElement rowElement in document.Descendants(ns + "row"))
                {
                    int rowIndex;
                    if (!int.TryParse((string)rowElement.Attribute("r"), out rowIndex)) continue;
                    SortedDictionary<int, string> cells = new SortedDictionary<int, string>();
                    foreach (XElement cell in rowElement.Elements(ns + "c"))
                    {
                        string reference = (string)cell.Attribute("r");
                        int column = ColumnIndexFromReference(reference);
                        string type = (string)cell.Attribute("t");
                        string value = string.Empty;
                        if (type == "inlineStr")
                            value = string.Concat(cell.Descendants(ns + "t").Select(t => t.Value).ToArray());
                        else
                        {
                            XElement valueElement = cell.Element(ns + "v");
                            if (valueElement != null) value = valueElement.Value;
                            if (type == "s" && value.Length > 0)
                            {
                                int index;
                                if (int.TryParse(value, out index) && index >= 0 && index < sharedStrings.Count)
                                    value = sharedStrings[index];
                            }
                        }
                        cells[column] = value;
                    }
                    rows[rowIndex] = cells;
                }

                List<List<string>> table = new List<List<string>>();
                foreach (KeyValuePair<int, SortedDictionary<int, string>> row in rows)
                {
                    if (row.Value.Count == 0) continue;
                    int maxColumn = row.Value.Keys.Max();
                    List<string> values = new List<string>();
                    for (int col = 1; col <= maxColumn; col++)
                    {
                        string value;
                        values.Add(row.Value.TryGetValue(col, out value) ? value : string.Empty);
                    }
                    table.Add(values);
                }
                return ParseTable(table);
            }
        }

        public static void ExportXlsx(string path, LinearSystemData data, IList<SolveResult> results)
        {
            if (File.Exists(path)) File.Delete(path);
            using (FileStream file = new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite))
            using (ZipArchive archive = new ZipArchive(file, ZipArchiveMode.Create))
            {
                WriteEntry(archive, "[Content_Types].xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                    "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                    "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                    "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                    "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                    "<Override PartName=\"/xl/worksheets/sheet2.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                    "<Override PartName=\"/xl/worksheets/sheet3.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                    "<Override PartName=\"/xl/worksheets/sheet4.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                    "</Types>");
                WriteEntry(archive, "_rels/.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>");
                WriteEntry(archive, "xl/workbook.xml",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets>" +
                    "<sheet name=\"Input A+B\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"Matrix A\" sheetId=\"2\" r:id=\"rId2\"/><sheet name=\"Vector B\" sheetId=\"3\" r:id=\"rId3\"/><sheet name=\"Vector X\" sheetId=\"4\" r:id=\"rId4\"/>" +
                    "</sheets></workbook>");
                WriteEntry(archive, "xl/_rels/workbook.xml.rels",
                    "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                    "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                    "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                    "<Relationship Id=\"rId2\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet2.xml\"/>" +
                    "<Relationship Id=\"rId3\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet3.xml\"/>" +
                    "<Relationship Id=\"rId4\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet4.xml\"/>" +
                    "</Relationships>");

                WriteWorksheet(archive, "xl/worksheets/sheet1.xml", BuildInputRows(data));
                WriteWorksheet(archive, "xl/worksheets/sheet2.xml", BuildMatrixRows(data));
                WriteWorksheet(archive, "xl/worksheets/sheet3.xml", BuildVectorBRows(data));
                WriteWorksheet(archive, "xl/worksheets/sheet4.xml", BuildVectorXRows(data, results));
            }
        }

        private static List<List<object>> BuildInputRows(LinearSystemData data)
        {
            List<List<object>> rows = new List<List<object>>();
            List<object> header = new List<object>();
            for (int col = 0; col < data.Size; col++) header.Add("A" + (col + 1));
            header.Add("B");
            rows.Add(header);
            for (int row = 0; row < data.Size; row++)
            {
                List<object> values = new List<object>();
                for (int col = 0; col < data.Size; col++) values.Add(data.A[row, col]);
                values.Add(data.B[row]);
                rows.Add(values);
            }
            return rows;
        }

        private static List<List<object>> BuildMatrixRows(LinearSystemData data)
        {
            List<List<object>> rows = new List<List<object>>();
            List<object> header = new List<object>();
            for (int col = 0; col < data.Size; col++) header.Add("A" + (col + 1));
            rows.Add(header);
            for (int row = 0; row < data.Size; row++)
            {
                List<object> values = new List<object>();
                for (int col = 0; col < data.Size; col++) values.Add(data.A[row, col]);
                rows.Add(values);
            }
            return rows;
        }

        private static List<List<object>> BuildVectorBRows(LinearSystemData data)
        {
            List<List<object>> rows = new List<List<object>>();
            rows.Add(new List<object> { "B" });
            for (int i = 0; i < data.Size; i++) rows.Add(new List<object> { data.B[i] });
            return rows;
        }

        private static List<List<object>> BuildVectorXRows(LinearSystemData data, IList<SolveResult> results)
        {
            List<List<object>> rows = new List<List<object>>();
            List<object> header = new List<object> { "Метод", "Время, мс", "Невязка ||AX+B||∞", "Статус" };
            for (int i = 0; i < data.Size; i++) header.Add("X" + (i + 1));
            rows.Add(header);
            if (results != null)
            {
                foreach (SolveResult result in results)
                {
                    List<object> row = new List<object>();
                    row.Add(result.Method);
                    row.Add(result.ElapsedMilliseconds);
                    row.Add(result.Success ? (object)result.ResidualInfinityNorm : string.Empty);
                    row.Add(result.Message + (string.IsNullOrEmpty(result.Warning) ? string.Empty : " Предупреждение: " + result.Warning));
                    for (int i = 0; i < data.Size; i++)
                        row.Add(result.Success && result.X != null ? (object)result.X[i] : string.Empty);
                    rows.Add(row);
                }
            }
            else
            {
                List<object> notCalculated = new List<object> { "—", string.Empty, string.Empty, "Решение ещё не рассчитано" };
                for (int i = 0; i < data.Size; i++) notCalculated.Add(string.Empty);
                rows.Add(notCalculated);
            }
            return rows;
        }

        private static void WriteWorksheet(ZipArchive archive, string entryName, List<List<object>> rows)
        {
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XElement sheetData = new XElement(ns + "sheetData");
            for (int rowIndex = 0; rowIndex < rows.Count; rowIndex++)
            {
                XElement row = new XElement(ns + "row", new XAttribute("r", rowIndex + 1));
                for (int colIndex = 0; colIndex < rows[rowIndex].Count; colIndex++)
                {
                    object value = rows[rowIndex][colIndex];
                    if (value == null) continue;
                    string cellRef = ColumnName(colIndex + 1) + (rowIndex + 1).ToString(CultureInfo.InvariantCulture);
                    XElement cell;
                    if (value is string)
                    {
                        cell = new XElement(ns + "c", new XAttribute("r", cellRef), new XAttribute("t", "inlineStr"),
                            new XElement(ns + "is", new XElement(ns + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), (string)value)));
                    }
                    else
                    {
                        double number = Convert.ToDouble(value, CultureInfo.InvariantCulture);
                        cell = new XElement(ns + "c", new XAttribute("r", cellRef),
                            new XElement(ns + "v", number.ToString("R", CultureInfo.InvariantCulture)));
                    }
                    row.Add(cell);
                }
                sheetData.Add(row);
            }
            XDocument document = new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), new XElement(ns + "worksheet", sheetData));
            ZipArchiveEntry entry = archive.CreateEntry(entryName, CompressionLevel.Optimal);
            using (Stream output = entry.Open()) document.Save(output);
        }

        private static void WriteEntry(ZipArchive archive, string name, string content)
        {
            ZipArchiveEntry entry = archive.CreateEntry(name, CompressionLevel.Optimal);
            using (StreamWriter writer = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
                writer.Write(content);
        }


        private static string FindFirstWorksheetPath(ZipArchive archive)
        {
            ZipArchiveEntry workbookEntry = archive.GetEntry("xl/workbook.xml");
            ZipArchiveEntry relsEntry = archive.GetEntry("xl/_rels/workbook.xml.rels");
            if (workbookEntry == null || relsEntry == null) return "xl/worksheets/sheet1.xml";

            XDocument workbook;
            XDocument rels;
            using (Stream input = workbookEntry.Open()) workbook = XDocument.Load(input);
            using (Stream input = relsEntry.Open()) rels = XDocument.Load(input);

            XNamespace mainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            XNamespace officeRelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
            XNamespace packageRelNs = "http://schemas.openxmlformats.org/package/2006/relationships";
            XElement firstSheet = workbook.Descendants(mainNs + "sheet").FirstOrDefault();
            if (firstSheet == null) return "xl/worksheets/sheet1.xml";
            string relationId = (string)firstSheet.Attribute(officeRelNs + "id");
            XElement relation = rels.Descendants(packageRelNs + "Relationship")
                .FirstOrDefault(r => (string)r.Attribute("Id") == relationId);
            if (relation == null) return "xl/worksheets/sheet1.xml";
            string target = (string)relation.Attribute("Target");
            if (string.IsNullOrEmpty(target)) return "xl/worksheets/sheet1.xml";
            if (target.StartsWith("/", StringComparison.Ordinal)) return target.TrimStart('/');
            if (target.StartsWith("xl/", StringComparison.Ordinal)) return target;
            return "xl/" + target.Replace("\\", "/");
        }

        private static List<string> ReadSharedStrings(ZipArchive archive)
        {
            List<string> strings = new List<string>();
            ZipArchiveEntry entry = archive.GetEntry("xl/sharedStrings.xml");
            if (entry == null) return strings;
            XDocument document;
            using (Stream input = entry.Open()) document = XDocument.Load(input);
            XNamespace ns = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
            foreach (XElement item in document.Descendants(ns + "si"))
                strings.Add(string.Concat(item.Descendants(ns + "t").Select(t => t.Value).ToArray()));
            return strings;
        }

        private static int ColumnIndexFromReference(string reference)
        {
            if (string.IsNullOrEmpty(reference)) return 0;
            int value = 0;
            for (int i = 0; i < reference.Length && char.IsLetter(reference[i]); i++)
                value = value * 26 + (char.ToUpperInvariant(reference[i]) - 'A' + 1);
            return value;
        }

        private static string ColumnName(int column)
        {
            StringBuilder result = new StringBuilder();
            while (column > 0)
            {
                int remainder = (column - 1) % 26;
                result.Insert(0, (char)('A' + remainder));
                column = (column - 1) / 26;
            }
            return result.ToString();
        }

        private static LinearSystemData ParseCsvMatrix(string csv)
        {
            if (string.IsNullOrWhiteSpace(csv))
                throw new InvalidDataException("CSV-файл пуст.");

            // Не выбираем разделитель по числу символов в первой строке:
            // запятая может быть десятичным разделителем внутри чисел.
            // Вместо этого проверяем каждый распространённый разделитель
            // по полной структуре таблицы и числовому содержимому.
            char[] candidates = new char[] { '\t', ';', ',' };
            List<string> errors = new List<string>();
            foreach (char delimiter in candidates)
            {
                List<List<string>> rows = ParseDelimitedText(csv, delimiter);
                try
                {
                    return ParseTable(rows);
                }
                catch (InvalidDataException ex)
                {
                    errors.Add(ex.Message);
                }
            }

            string detail = errors.Count == 0 ? "Не удалось прочитать строки таблицы." : errors[errors.Count - 1];
            throw new InvalidDataException(
                "Не удалось определить разделитель CSV или распознать матрицу. Поддерживаются TAB, точка с запятой и запятая; для десятичной запятой обычно используется разделитель ';'. " + detail);
        }

        private static List<List<string>> ParseDelimitedText(string text, char delimiter)
        {
            List<List<string>> rows = new List<List<string>>();
            List<string> row = new List<string>();
            StringBuilder field = new StringBuilder();
            bool quoted = false;
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                if (ch == '"')
                {
                    if (quoted && i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else quoted = !quoted;
                }
                else if (!quoted && ch == delimiter)
                {
                    row.Add(field.ToString().Trim());
                    field.Length = 0;
                }
                else if (!quoted && (ch == '\r' || ch == '\n'))
                {
                    if (ch == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    row.Add(field.ToString().Trim());
                    field.Length = 0;
                    if (row.Any(x => x.Length > 0)) rows.Add(row);
                    row = new List<string>();
                }
                else field.Append(ch);
            }
            row.Add(field.ToString().Trim());
            if (row.Any(x => x.Length > 0)) rows.Add(row);
            return rows;
        }

        private static LinearSystemData ParseTable(List<List<string>> sourceRows)
        {
            List<List<string>> rows = sourceRows.Where(r => r.Any(c => !string.IsNullOrWhiteSpace(c))).ToList();
            if (rows.Count == 0) throw new InvalidDataException("Таблица не содержит данных.");

            // Если первая строка содержит заголовки, пропускаем её.
            bool firstRowNumeric = rows[0].Count > 0;
            for (int i = 0; i < rows[0].Count; i++)
            {
                double ignored;
                if (!NumberParser.TryParse(rows[0][i], out ignored)) { firstRowNumeric = false; break; }
            }
            if (!firstRowNumeric) rows.RemoveAt(0);
            if (rows.Count < 2 || rows.Count > 50)
                throw new InvalidDataException("Количество строк с коэффициентами должно быть от 2 до 50.");

            int n = rows.Count;
            int expectedColumns = n + 1;
            double[,] matrix = new double[n, n];
            double[] vector = new double[n];
            for (int row = 0; row < n; row++)
            {
                List<string> cells = rows[row];
                while (cells.Count > expectedColumns && string.IsNullOrWhiteSpace(cells[cells.Count - 1]))
                    cells.RemoveAt(cells.Count - 1);
                if (cells.Count != expectedColumns)
                    throw new InvalidDataException("В строке " + (row + 1) + " должно быть ровно " + expectedColumns + " значений: N коэффициентов A и один коэффициент B.");
                for (int col = 0; col < n; col++)
                {
                    double value;
                    if (!NumberParser.TryParse(cells[col], out value))
                        throw new InvalidDataException("Некорректный коэффициент A" + (col + 1) + " в строке " + (row + 1) + ".");
                    matrix[row, col] = value;
                }
                if (!NumberParser.TryParse(cells[n], out vector[row]))
                    throw new InvalidDataException("Некорректный коэффициент B в строке " + (row + 1) + ".");
            }
            return new LinearSystemData(matrix, vector);
        }

        public static string ExportToGoogleSheets(string endpoint, string token, LinearSystemData data, IList<SolveResult> results)
        {
            if (string.IsNullOrWhiteSpace(endpoint)) throw new ArgumentException("Не указан URL Google Apps Script.");
            if (string.IsNullOrWhiteSpace(token)) throw new ArgumentException("Не указан секретный токен Google Apps Script.");
            Uri uri;
            if (!Uri.TryCreate(endpoint, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttps)
                throw new ArgumentException("URL Google Apps Script должен быть корректной HTTPS-ссылкой.");

            string json = BuildGoogleExportJson(token, data, results);
            byte[] bytes = Encoding.UTF8.GetBytes(json);
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(uri);
            request.Method = "POST";
            request.ContentType = "application/json; charset=utf-8";
            request.UserAgent = "LinearSystemsWinFormsMono/1.0";
            request.Timeout = 30000;
            request.ReadWriteTimeout = 30000;
            request.ContentLength = bytes.Length;
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            using (Stream stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length);
            using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
            using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
            {
                string responseText = reader.ReadToEnd();
                Match match = Regex.Match(responseText, "\\\"url\\\"\\s*:\\s*\\\"([^\\\"]+)\\\"");
                if (match.Success) return match.Groups[1].Value.Replace("\\/", "/");
                if (responseText.IndexOf("<html", StringComparison.OrdinalIgnoreCase) >= 0)
                    throw new InvalidOperationException("Google Apps Script вернул HTML. Проверьте URL развернутого Web App и права доступа.");
                throw new InvalidOperationException("Google Apps Script не вернул ссылку на созданную таблицу. Ответ: " + responseText);
            }
        }

        private static string BuildGoogleExportJson(string token, LinearSystemData data, IList<SolveResult> results)
        {
            StringBuilder json = new StringBuilder();
            json.Append("{\"token\":").Append(JsonString(token ?? string.Empty));
            json.Append(",\"title\":").Append(JsonString("СЛАУ — результаты " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)));
            json.Append(",\"A\":[");
            for (int row = 0; row < data.Size; row++)
            {
                if (row > 0) json.Append(',');
                json.Append('[');
                for (int col = 0; col < data.Size; col++)
                {
                    if (col > 0) json.Append(',');
                    json.Append(data.A[row, col].ToString("R", CultureInfo.InvariantCulture));
                }
                json.Append(']');
            }
            json.Append("],\"B\":[");
            for (int i = 0; i < data.Size; i++)
            {
                if (i > 0) json.Append(',');
                json.Append('[').Append(data.B[i].ToString("R", CultureInfo.InvariantCulture)).Append(']');
            }
            json.Append("],\"X\":[");
            json.Append('[').Append(JsonString("Метод")).Append(',').Append(JsonString("Время, мс")).Append(',').Append(JsonString("Невязка")).Append(',').Append(JsonString("Статус"));
            for (int i = 0; i < data.Size; i++) json.Append(',').Append(JsonString("X" + (i + 1)));
            json.Append(']');
            if (results != null)
            {
                foreach (SolveResult result in results)
                {
                    json.Append(",[");
                    json.Append(JsonString(result.Method)).Append(',');
                    json.Append(result.ElapsedMilliseconds.ToString("R", CultureInfo.InvariantCulture)).Append(',');
                    json.Append(result.Success ? result.ResidualInfinityNorm.ToString("R", CultureInfo.InvariantCulture) : "null").Append(',');
                    string status = result.Message + (string.IsNullOrEmpty(result.Warning) ? string.Empty : " Предупреждение: " + result.Warning);
                    json.Append(JsonString(status));
                    for (int i = 0; i < data.Size; i++)
                    {
                        json.Append(',');
                        if (result.Success && result.X != null) json.Append(result.X[i].ToString("R", CultureInfo.InvariantCulture));
                        else json.Append("null");
                    }
                    json.Append(']');
                }
            }
            else
            {
                json.Append(",[").Append(JsonString("—")).Append(",null,null,").Append(JsonString("Решение ещё не рассчитано"));
                for (int i = 0; i < data.Size; i++) json.Append(",null");
                json.Append(']');
            }
            json.Append("]}");
            return json.ToString();
        }

        private static string JsonString(string value)
        {
            StringBuilder result = new StringBuilder("\"");
            foreach (char ch in value ?? string.Empty)
            {
                switch (ch)
                {
                    case '"': result.Append("\\\""); break;
                    case '\\': result.Append("\\\\"); break;
                    case '\n': result.Append("\\n"); break;
                    case '\r': result.Append("\\r"); break;
                    case '\t': result.Append("\\t"); break;
                    default:
                        if (ch < 32) result.Append("\\u").Append(((int)ch).ToString("x4"));
                        else result.Append(ch);
                        break;
                }
            }
            result.Append('"');
            return result.ToString();
        }
    }
}
