/**
 * Google Apps Script endpoint for LinearSystemsWinFormsMono.
 * Deploy as a Web App: Execute as you, access: Anyone.
 * Replace SHARED_TOKEN with the same secret entered in the desktop app.
 * Do not use this endpoint for confidential spreadsheets if it is publicly accessible.
 */
const SHARED_TOKEN = "CHANGE_THIS_TO_A_LONG_RANDOM_SECRET";

function doPost(e) {
  try {
    const payload = JSON.parse(e.postData.contents);
    if (!payload || payload.token !== SHARED_TOKEN) {
      return jsonResponse({ error: "Invalid token" });
    }

    const spreadsheet = SpreadsheetApp.create(payload.title || "SLAU results");
    const inputRows = [];
    const matrix = payload.A || [];
    const vector = payload.B || [];
    const n = matrix.length;
    if (n < 2 || n > 50 || vector.length !== n) {
      throw new Error("Размер системы должен быть от 2 до 50, а длины A и B должны совпадать.");
    }
    for (let row = 0; row < n; row++) {
      if (!Array.isArray(matrix[row]) || matrix[row].length !== n ||
          !Array.isArray(vector[row]) || vector[row].length !== 1) {
        throw new Error("Неверная структура матрицы A или вектора B.");
      }
      for (let column = 0; column < n; column++) {
        if (typeof matrix[row][column] !== "number" || !Number.isFinite(matrix[row][column])) {
          throw new Error("Матрица A содержит некорректное число.");
        }
      }
      if (typeof vector[row][0] !== "number" || !Number.isFinite(vector[row][0])) {
        throw new Error("Вектор B содержит некорректное число.");
      }
    }
    const inputHeader = [];
    for (let column = 0; column < n; column++) inputHeader.push("A" + (column + 1));
    inputHeader.push("B");
    inputRows.push(inputHeader);
    for (let row = 0; row < n; row++) inputRows.push(matrix[row].concat([vector[row][0]]));

    const inputSheet = spreadsheet.getSheets()[0];
    inputSheet.setName("Input A+B");
    writeTable(inputSheet, inputRows);

    const matrixSheet = spreadsheet.insertSheet("Matrix A");
    writeTable(matrixSheet, matrix);

    const vectorBSheet = spreadsheet.insertSheet("Vector B");
    writeTable(vectorBSheet, vector);

    const vectorXSheet = spreadsheet.insertSheet("Vector X");
    writeTable(vectorXSheet, payload.X || []);

    return jsonResponse({ url: spreadsheet.getUrl(), title: spreadsheet.getName() });
  } catch (error) {
    return jsonResponse({ error: String(error) });
  }
}

function writeTable(sheet, values) {
  if (!values || values.length === 0) return;
  const width = Math.max.apply(null, values.map(function(row) { return row.length; }));
  const normalized = values.map(function(row) {
    const copy = row.slice();
    while (copy.length < width) copy.push("");
    return copy;
  });
  sheet.getRange(1, 1, normalized.length, width).setValues(normalized);
  sheet.setFrozenRows(1);
  sheet.autoResizeColumns(1, width);
}

function jsonResponse(object) {
  return ContentService.createTextOutput(JSON.stringify(object))
    .setMimeType(ContentService.MimeType.JSON);
}
