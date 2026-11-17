"""Writes loader.txt, which names the only BepInEx version the installer puts in the game.

Usage: python installer/pin_loader.py <archive.zip> <download address> <version> <broken builds, separated by commas>
Run it only for a version confirmed in the game. The installer refuses any other file.
"""
import hashlib
import pathlib
import sys
import zipfile

archive, url, version, broken = sys.argv[1:]
sha = lambda b: hashlib.sha256(b).hexdigest()
data = pathlib.Path(archive).read_bytes()
with zipfile.ZipFile(archive) as z:
    # The files that decide whether the mod can start. The settings file of Doorstop can be changed by the player.
    names = sorted(n for n in z.namelist() if n in ("winhttp.dll", "changelog.txt") or n.startswith("BepInEx/core/") and n.endswith(".dll"))
    lines = [f"{sha(z.read(n))}  {n}" for n in names]
head = [f"version={version}", f"url={url}", f"sha256={sha(data)}", f"broken={broken}"]
(pathlib.Path(__file__).parent / "loader.txt").write_text("\n".join(head + lines) + "\n", "utf-8", newline="\n")
print(len(lines), "files pinned")
