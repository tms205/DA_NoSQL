import os
import sys
import zipfile
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUTPUT_DIR = ROOT / "output"
ZIP_PATH = OUTPUT_DIR / "VietFilm_NoSQL_Final_CSharp.zip"

EXCLUDE_DIRS = {
    "bin", "obj", ".vs", ".keys", ".git", "__pycache__"
}

def should_exclude(rel_path):
    # Check if any part of the path is an excluded directory
    parts = rel_path.parts
    for part in parts[:-1]:
        if part in EXCLUDE_DIRS:
            return True
    
    filename = parts[-1]
    # Never include zip files or python cache
    if filename.endswith(".zip") or filename.endswith(".pyc"):
        return True
        
    return False

def package_project():
    OUTPUT_DIR.mkdir(parents=True, exist_ok=True)
    
    with tempfile.NamedTemporaryFile(suffix=".zip", delete=False) as tf:
        temp_zip_path = Path(tf.name)

    print(f"Packaging project from {ROOT} ...", flush=True)
    count = 0
    with zipfile.ZipFile(temp_zip_path, 'w', zipfile.ZIP_DEFLATED) as zf:
        for root, dirs, files in os.walk(ROOT):
            # Prune excluded directories
            dirs[:] = [d for d in dirs if d not in EXCLUDE_DIRS]
            
            for file in files:
                file_path = Path(root) / file
                rel_path = file_path.relative_to(ROOT)

                if should_exclude(rel_path):
                    continue

                arcname = str(rel_path).replace("\\", "/")
                zf.write(file_path, arcname)
                count += 1

    # Overwrite final zip
    if ZIP_PATH.exists():
        ZIP_PATH.unlink()
    
    # Move temp zip to final destination
    import shutil
    shutil.move(str(temp_zip_path), str(ZIP_PATH))

    zip_size_mb = ZIP_PATH.stat().st_size / (1024 * 1024)
    print(f"Successfully packed {count} files into {ZIP_PATH} ({zip_size_mb:.2f} MB)", flush=True)

if __name__ == "__main__":
    sys.stdout.reconfigure(encoding='utf-8')
    package_project()
