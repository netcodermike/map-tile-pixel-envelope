from pathlib import Path
from tempfile import TemporaryDirectory
import json
import subprocess
import sys

root = Path(__file__).resolve().parent
spec = json.loads((root / "check.json").read_text(encoding="utf-8"))
command = [sys.executable if item == "{python}" else item for item in spec["command"]]
result = subprocess.run([*command, "sample.json"], cwd=root, check=True, capture_output=True, text=True)
report = json.loads(result.stdout)
assert all(report[key] == value for key, value in spec["expected"].items()), report
invalid = subprocess.run([*command, "check.json"], cwd=root, capture_output=True, text=True)
assert invalid.returncode == 2 and invalid.stderr, "Malformed input was accepted"

def run_case(values, *, error=None):
    with TemporaryDirectory() as directory:
        path = Path(directory) / "case.json"
        path.write_text(json.dumps(values), encoding="utf-8")
        result = subprocess.run([*command, str(path)], cwd=root, capture_output=True, text=True, timeout=30)
    if error is not None:
        assert result.returncode == 2 and error in result.stderr, result
        return None
    assert result.returncode == 0, result
    return json.loads(result.stdout)

directory = subprocess.run([*command, "."], cwd=root, capture_output=True, text=True, timeout=30)
assert directory.returncode == 2 and directory.stderr and "Unhandled exception" not in directory.stderr, directory

def coordinate(label, latitude, longitude):
    return {"label": label, "latitude": latitude, "longitude": longitude}
result = run_case({"zoom": 1, "include_pixel_bounds": True, "points": [
    coordinate("Northwest of origin", 1e-15, -1e-15), coordinate("Origin", 0, 0),
    coordinate("Wrapped antimeridian", 0, 180)]})
northwest, origin, seam = result["locations"]
assert northwest["global_pixel"] == [255,255] and northwest["tile"] == [0,0], northwest
assert origin["global_pixel"] == [256,256] and origin["tile"] == [1,1], origin
assert seam["global_pixel"] == [0,256] and seam["longitude_wrapped"], seam
assert northwest["pixel_bounds"]["east"] == northwest["pixel_bounds"]["south"] == 0, northwest
assert origin["pixel_bounds"]["west"] == origin["pixel_bounds"]["north"] == 0, origin
report = run_case({"zoom": 30, "tile_size": 512, "include_pixel_bounds": True,
                   "points": [coordinate("Clipped", 90, -180)]})["locations"][0]
assert report["global_pixel"] == [0,0] and report["latitude_clipped"], report
pixel = report["pixel_bounds"]
assert pixel["west"] < pixel["east"] and pixel["south"] < pixel["north"], pixel

print("Sample, invalid input, and regression checks passed.")
