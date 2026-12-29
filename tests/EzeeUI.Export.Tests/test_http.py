"""Real loopback API integration tests against the .NET 10 synthetic demo; no external requests."""
import io
import json
import os
import subprocess
import tempfile
import time
import unittest
import urllib.error
import urllib.request
import urllib.parse
import xml.etree.ElementTree as ET
import zipfile

BASE = "http://127.0.0.1:5086/api/exports"
NS = {"s": "http://schemas.openxmlformats.org/spreadsheetml/2006/main"}


def request(method, path="", body=None, owner="demo-alice", expected=200):
    headers = {"X-Demo-Owner": owner} if owner else {}
    data = None
    if body is not None:
        data = json.dumps(body).encode()
        headers["Content-Type"] = "application/json"
    req = urllib.request.Request(BASE + path, data=data, headers=headers, method=method)
    try:
        res = urllib.request.urlopen(req, timeout=10)
    except urllib.error.HTTPError as ex:
        res = ex
    with res:
        payload = res.read()
        if res.status != expected:
            raise AssertionError(f"{method} {path}: expected {expected}, got {res.status} {payload[:1000]}")
        return json.loads(payload) if res.headers.get("Content-Type", "").startswith("application/json") else payload


def grid_rows(query, owner="demo-alice", expected=200):
    # Resolve the sibling API route explicitly rather than relying on URL normalization.
    url = "http://127.0.0.1:5086/api/export-demo/rows?query=" + urllib.parse.quote(json.dumps(query))
    req = urllib.request.Request(url, headers={"X-Demo-Owner": owner} if owner else {})
    try:
        response = urllib.request.urlopen(req, timeout=10)
    except urllib.error.HTTPError as ex:
        response = ex
    with response:
        assert response.status == expected, (response.status, response.read())
        return json.loads(response.read()) if expected == 200 else None


def start(scope="current", fmt="xlsx", page=0, size=3, bounds=None, filter_amount=None, search="", owner="demo-alice"):
    query = {"pageIndex": page, "pageSize": size, "sortKey": "amount", "direction": "descending", "search": search}
    if search:
        query["searchFields"] = ["customer"]
    if filter_amount is not None:
        query["filters"] = [{"columnKey": "amount", "kind": "number", "operation": "lessOrEqual", "value": str(filter_amount)}]
    body = {"scope": scope, "format": fmt, "query": query}
    if bounds:
        body.update({"fromPage": bounds[0], "toPage": bounds[1]})
    return request("POST", body=body, owner=owner, expected=202)


def finish(job, owner="demo-alice"):
    observed = []
    for _ in range(200):
        state = request("GET", "/" + job["id"], owner=owner)
        observed.append(state)
        if state["status"] in ("completed", "failed", "cancelled"):
            return state, observed
        time.sleep(.025)
    raise AssertionError("Job timed out")


def workbook_rows(job, owner="demo-alice"):
    payload = request("GET", "/" + job["id"] + "/download", owner=owner)
    with zipfile.ZipFile(io.BytesIO(payload)) as book:
        sheet = ET.fromstring(book.read("xl/worksheets/sheet1.xml"))
        cells = sheet.findall(".//s:c", NS)
        assert all(c.attrib["t"] == "inlineStr" and c.find("s:f", NS) is None for c in cells)
        return [[c.find("s:is/s:t", NS).text for c in row.findall("s:c", NS)] for row in sheet.findall(".//s:row", NS)]


class ExportHttpTests(unittest.TestCase):
    def good(self, job, total):
        state, history = finish(job)
        self.assertEqual("completed", state["status"], state)
        self.assertEqual(total, state["rowsProcessed"])
        self.assertEqual(total, state["totalRows"])
        self.assertEqual(sorted(x["rowsProcessed"] for x in history), [x["rowsProcessed"] for x in history])
        return history

    def test_01_current_page(self):
        job = start(page=1)
        self.good(job, 3)
        rows = workbook_rows(job)
        self.assertEqual(["Id", "Customer", "Note", "Amount"], rows[0])
        self.assertEqual(["6", "5", "4"], [r[0] for r in rows[1:]])

    def test_02_all_matching_and_actual_progress(self):
        job = start("allMatching", page=2, size=1, filter_amount=80, search="Customer")
        history = self.good(job, 8)
        self.assertTrue(any(x["status"] == "running" and 0 < x["rowsProcessed"] < 8 for x in history))
        rows = workbook_rows(job)
        self.assertEqual(list("87654321"), [r[0] for r in rows[1:]])
        self.assertTrue(rows[-1][2].startswith("=SUM(1,2)"))
        self.assertTrue(rows[-1][2].endswith("END-OF-NOTE"))

    def test_03_range(self):
        job = start("pageRange", bounds=(2, 3), filter_amount=80)
        self.good(job, 5)
        self.assertEqual(["5", "4", "3", "2", "1"], [r[0] for r in workbook_rows(job)[1:]])

    def test_04_pdf_full_text_and_pages(self):
        job = start("allMatching", fmt="pdf", size=1, filter_amount=80)
        self.good(job, 8)
        pdf = request("GET", "/" + job["id"] + "/download")
        self.assertTrue(pdf.startswith(b"%PDF"))
        with tempfile.TemporaryDirectory() as directory:
            path = os.path.join(directory, "export.pdf")
            with open(path, "wb") as file:
                file.write(pdf)
            output = subprocess.check_output(["pdftotext", path, "-"]).decode()
            self.assertIn("END-OF-NOTE", output)
            self.assertIn("=SUM(1,2)", output)
            self.assertGreaterEqual(output.count("\f"), 2)
            self.assertGreaterEqual(output.count("x"), 1500)
            self.assertIn("Customer 8", output)

    def test_05_row_limit(self):
        state, _ = finish(start("allMatching"))
        self.assertEqual("failed", state["status"])
        self.assertIn("limit", state["error"])
        request("GET", "/" + state["id"] + "/download", expected=404)

    def test_06_invalid_scope_and_range(self):
        query = {"pageIndex": 0, "pageSize": 3}
        request("POST", body={"scope": "invalid", "format": "xlsx", "query": query}, expected=400)
        request("POST", body={"scope": "pageRange", "format": "xlsx", "query": query, "fromPage": 0, "toPage": 2}, expected=400)
        request("POST", body={"scope": "current", "format": "csv", "query": query}, expected=400)
        state, _ = finish(start("pageRange", bounds=(4, 5)))
        self.assertEqual("failed", state["status"])
        self.assertIn("outside", state["error"])

    def test_07_owner_isolation(self):
        job = start()
        self.good(job, 3)
        for method, suffix in (("GET", ""), ("GET", "/download"), ("DELETE", "")):
            request(method, "/" + job["id"] + suffix, owner="demo-bob", expected=404)
        request("GET", "/" + job["id"], owner="", expected=401)
        other = start(owner="demo-bob")
        state, _ = finish(other, owner="demo-bob")
        self.assertEqual("completed", state["status"])
        self.assertEqual(["109", "108", "107"], [r[0] for r in workbook_rows(other, "demo-bob")[1:]])

    def test_08_cancel(self):
        job = start("allMatching", size=1, filter_amount=80)
        request("DELETE", "/" + job["id"])
        state, _ = finish(job)
        self.assertEqual("cancelled", state["status"])
        request("GET", "/" + job["id"] + "/download", expected=404)

    def test_09_unauthorized_query_field(self):
        query = {"pageIndex": 0, "pageSize": 3, "search": "anything", "searchFields": ["note"]}
        job = request("POST", body={"scope": "current", "format": "xlsx", "query": query}, expected=202)
        state, _ = finish(job)
        self.assertEqual("failed", state["status"])
        self.assertIn("not authorized", state["error"])

    def test_10_empty_current_page_and_invalid_direction(self):
        job = start(page=20)
        self.good(job, 0)
        self.assertEqual([["Id", "Customer", "Note", "Amount"]], workbook_rows(job))
        request("POST", body={"scope": "current", "format": "xlsx", "query": {
            "pageIndex": 0, "pageSize": 3, "direction": "sideways"}}, expected=400)

    def test_11_grid_and_export_scopes_share_same_filtered_data(self):
        owner = "demo-bob"
        query = {"pageIndex": 0, "pageSize": 3, "sortKey": "amount", "direction": "descending",
                 "search": "Customer 10", "searchFields": ["customer"],
                 "filters": [{"columnKey": "amount", "kind": "number", "operation": "lessOrEqual", "value": "1080"}]}
        pages = [grid_rows({**query, "pageIndex": i}, owner) for i in range(3)]
        self.assertEqual([8, 8, 8], [page["totalCount"] for page in pages])
        rows = [row for page in pages for row in page["items"]]
        self.assertEqual(list(range(108, 100, -1)), [r["id"] for r in rows])
        self.assertTrue(all(isinstance(r["amount"], int) for r in rows))
        for scope, expected_rows, bounds in (
            ("current", pages[1]["items"], {}),
            ("allMatching", rows, {}),
            ("pageRange", pages[1]["items"] + pages[2]["items"], {"fromPage": 2, "toPage": 3}),
        ):
            job = request("POST", body={"format": "xlsx", "scope": scope, "query": {**query, "pageIndex": 1}, **bounds},
                          owner=owner, expected=202)
            state, _ = finish(job, owner)
            self.assertEqual("completed", state["status"], state)
            self.assertEqual(len(expected_rows), state["rowsProcessed"])
            self.assertEqual([[str(r["id"]), r["customer"], r["note"], str(r["amount"])] for r in expected_rows],
                             workbook_rows(job, owner)[1:])

    def test_12_grid_query_rejects_unauthorized_fields_and_identity(self):
        query = {"pageIndex": 0, "pageSize": 3, "search": "Customer", "searchFields": ["note"]}
        grid_rows(query, expected=400)
        grid_rows({"pageSize": 251}, expected=400)
        grid_rows({"pageSize": 3, "direction": "sideways"}, expected=400)
        grid_rows({"pageSize": 3}, owner="", expected=401)
        grid_rows({"pageSize": 3}, owner="untrusted", expected=401)

if __name__ == "__main__":
    unittest.main(verbosity=2)
