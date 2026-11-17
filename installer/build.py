"""Builds KingdomAccess-Setup.exe, which holds the mod. Publishes nothing.

Usage: python installer/build.py [--zip archive] [--out folder] [--version x.y.z]
By default: takes dist/KingdomAccess-<version>.zip, made by tools/make_release.py, and writes into dist/.
--version is for the tests: the real number is in AccessMod.cs.
The file name never changes: the update looks for it, and links keep working.
"""
import argparse
import io
import os
import pathlib
import re
import subprocess
import tempfile
import zipfile

HERE = pathlib.Path(__file__).resolve().parent
ROOT = HERE.parent
PREFIX = "BepInEx/plugins/KingdomAccess/"
NAME = "KingdomAccess-Setup.exe"


def build(archive, out, version, loader=HERE / "loader.txt"):
    payload = io.BytesIO()
    with zipfile.ZipFile(archive) as source, zipfile.ZipFile(payload, "w", zipfile.ZIP_DEFLATED) as target:
        names = [n for n in source.namelist() if not n.endswith("/")]
        foreign = [n for n in names if not n.startswith(PREFIX)]
        if foreign or PREFIX + "KingdomAccess.Core.dll" not in names:
            raise SystemExit(f"{archive} is not a release of the mod: {foreign[:5]}")
        for n in names:
            target.writestr(n[len(PREFIX):], source.read(n))
    out.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory() as d:
        temp = pathlib.Path(d)
        (temp / "mod.zip").write_bytes(payload.getvalue())
        (temp / "Version.cs").write_text(f'''using System.Reflection;
[assembly: AssemblyTitle("Kingdom Access Setup")]
[assembly: AssemblyProduct("Kingdom Access")]
[assembly: AssemblyCompany("Kaminosekai")]
[assembly: AssemblyVersion("{version}.0")]
[assembly: AssemblyInformationalVersion("{version}")]
''', "utf-8")
        compiler = pathlib.Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
        references = ["System.IO.Compression", "System.IO.Compression.FileSystem", "System.Web.Extensions", "System.Windows.Forms", "Microsoft.CSharp", "System.Core"]
        subprocess.run([str(compiler), "/nologo", "/codepage:65001", "/target:winexe", "/platform:x64", "/optimize+", "/warnaserror+",
                        f"/win32manifest:{HERE / 'app.manifest'}", f"/resource:{temp / 'mod.zip'},mod.zip", f"/resource:{loader},loader.txt",
                        f"/out:{out / NAME}", *(f"/r:{r}.dll" for r in references), str(temp / "Version.cs"), *map(str, sorted(HERE.glob("*.cs")))], check=True)
    return out / NAME


if __name__ == "__main__":
    source = (ROOT / "src/KingdomAccess.Core/AccessMod.cs").read_text("utf-8")
    p = argparse.ArgumentParser()
    p.add_argument("--version", default=re.search(r'Version = "([^"]+)"', source).group(1))
    p.add_argument("--zip", type=pathlib.Path)
    p.add_argument("--out", type=pathlib.Path, default=ROOT / "dist")
    a = p.parse_args()
    exe = build(a.zip or ROOT / "dist" / f"KingdomAccess-{a.version}.zip", a.out, a.version)
    print(exe, exe.stat().st_size // 1024, "KB")
