import os
import subprocess
import zipfile
from pathlib import Path
import xml.etree.ElementTree as ET
root=Path(os.environ.get("EZEE_BLAZOR_DOWNLOADS","/tmp/ezee-blazor-downloads"))
ns={"m":"http://schemas.openxmlformats.org/spreadsheetml/2006/main"}
def ids(file):
    with zipfile.ZipFile(root/file) as z:
        sheet=ET.fromstring(z.read("xl/worksheets/sheet1.xml"))
    rows=sheet.findall(".//m:row",ns)
    return [int(row.find("m:c/m:is/m:t",ns).text) for row in rows[1:]]
assert ids("current.xlsx")==[6,7,8]
assert ids("all.xlsx")==[3,4,5,6,7,8,9]
assert ids("range.xlsx")==[6,7,8,9]
assert ids("recovered.xlsx")==list(range(1,10))
pdf=subprocess.check_output(["pdftotext",str(root/"all.pdf"),"-"],text=True)
assert "END-OF-NOTE" in pdf and "Customer 9" in pdf
print("PASS exact XLSX row IDs for all three scopes; PDF contains full long note and final record")
