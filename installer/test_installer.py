"""Tests the installer with a fake game, a fake Steam, a fake BepInEx and a fake GitHub. Usage: python installer/test_installer.py [test name]
Shows no window. The registry key, shortcut and folders have their own names: a mod really installed on this computer is not touched.
"""
import functools
import hashlib
import http.server
import json
import os
import pathlib
import shutil
import subprocess
import tempfile
import threading
import time
import unittest
import uuid
import winreg
import zipfile

import build

CSC = pathlib.Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
MOD = "BepInEx/plugins/KingdomAccess"
CFG = "BepInEx/config/kingdom.access.cfg"
LOADER_ZIP = "BepInEx fake.zip"
sha = lambda b: hashlib.sha256(b).hexdigest()


class Handler(http.server.SimpleHTTPRequestHandler):
    def translate_path(self, path):
        return os.path.join(self.directory, path.rsplit("/", 1)[-1])

    def log_message(self, *a):
        pass


def core_dll(folder, version):
    """A real library, because the installer reads its version."""
    source = folder / "v.cs"
    source.write_text(f'[assembly: System.Reflection.AssemblyInformationalVersion("{version}")]')
    out = folder / f"{uuid.uuid4().hex}.dll"
    subprocess.run([CSC, "/nologo", "/target:library", f"/out:{out}", source], check=True)
    return out.read_bytes()


def mod_zip(file, version, extra=()):
    files = {"KingdomAccess.Core.dll": f"core {version}", "KingdomAccess.BepInEx.dll": f"plugin {version}", "Lang/en.json": f"en {version}",
             "Sounds/dawn.wav": f"dawn {version}", "Sounds/Earcons/wall.wav": "wall", **dict(extra)}
    with zipfile.ZipFile(file, "w") as z:
        for n, t in files.items():
            z.writestr(build.PREFIX + n, t)


class Installer(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.shared = pathlib.Path(tempfile.mkdtemp(prefix="ka é ")).resolve()
        cls.core = core_dll(cls.shared, "6.0.0-be.793+good")
        with zipfile.ZipFile(cls.shared / "loader.zip", "w") as z:
            pins = {"winhttp.dll": b"good winhttp", "changelog.txt": b"log", "BepInEx/core/BepInEx.Core.dll": cls.core}
            for n, b in {**pins, "doorstop_config.ini": b"ini", ".doorstop_version": b"4", "dotnet/coreclr.dll": b"clr"}.items():
                z.writestr(n, b)
            z.writestr("BepInEx/plugins/", b"")
        pin = [f"version=6.0.0-be.793 Fake", f"url=https://example.invalid/{LOADER_ZIP.replace(' ', '%20')}", "sha256=" + sha((cls.shared / "loader.zip").read_bytes()), "broken=794"]
        (cls.shared / "loader.txt").write_text("\n".join(pin + [f"{sha(b)}  {n}" for n, b in pins.items()]))
        mod_zip(cls.shared / "1.zip", "0.1.0", {"old-file.txt": "old"}.items())
        mod_zip(cls.shared / "2.zip", "0.2.0")
        cls.v1, cls.v2 = (build.build(cls.shared / f"{i}.zip", cls.shared / str(i), f"0.{i}.0", cls.shared / "loader.txt") for i in (1, 2))

    @classmethod
    def tearDownClass(cls):
        shutil.rmtree(cls.shared, ignore_errors=True)

    def setUp(self):
        self.base = pathlib.Path(tempfile.mkdtemp(prefix="ka é ")).resolve()
        self.steam, self.web, self.key = self.base / "Steam", self.base / "web", uuid.uuid4().hex[:8]
        self.web.mkdir()
        shutil.copy(self.shared / "loader.zip", self.web)
        self.server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), functools.partial(Handler, directory=str(self.web)))
        threading.Thread(target=self.server.serve_forever, daemon=True).start()
        self.github = f"http://127.0.0.1:{self.server.server_port}"
        self.env = {**os.environ, "KA_STEAM": str(self.steam), "KA_KEY": self.key, "KA_GITHUB": self.github,
                    "KA_MESSAGES": str(self.base / "messages.txt"), "KA_ANSWERS": str(self.base / "answers.txt")}
        self.game = self.make_game(self.steam / "steamapps/common/Kingdom Two Crowns")

    def tearDown(self):
        self.server.shutdown()
        self.server.server_close()
        try:
            winreg.DeleteKey(winreg.HKEY_CURRENT_USER, self.registry())
        except OSError:
            pass
        shutil.rmtree(pathlib.Path(tempfile.gettempdir()) / f"KingdomAccessSetup{self.key}", ignore_errors=True)
        shutil.rmtree(self.base, ignore_errors=True)

    # ------------------------------------------------------------ tools

    def registry(self):
        return rf"Software\Microsoft\Windows\CurrentVersion\Uninstall\KingdomAccess-test{self.key}"

    def declared(self):
        try:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, self.registry()) as k:
                return winreg.QueryValueEx(k, "DisplayVersion")[0], winreg.QueryValueEx(k, "InstallLocation")[0]
        except OSError:
            return None

    def make_game(self, folder):
        folder.mkdir(parents=True)
        (folder / "KingdomTwoCrowns.exe").write_text("game")
        (folder / "GameAssembly.dll").write_text("game")
        return folder

    def put(self, rel, content=""):
        f = self.game / rel
        f.parent.mkdir(parents=True, exist_ok=True)
        f.write_bytes(content if isinstance(content, bytes) else content.encode())

    def read(self, rel):
        f = self.game / rel
        return f.read_bytes().decode("utf-8", "replace") if f.exists() else None

    def tree(self):
        return {str(f.relative_to(self.game)): f.read_bytes() for f in self.game.rglob("*") if f.is_file()}

    def messages(self):
        f = self.base / "messages.txt"
        return f.read_text("utf-8") if f.exists() else ""

    def run_setup(self, exe, *args, answers=(), code=0, env=()):
        """Runs a program with these answers, and returns everything it said."""
        (self.base / "messages.txt").unlink(missing_ok=True)
        (self.base / "answers.txt").write_text("".join(a + "\n" for a in answers), "utf-8")
        r = subprocess.run([str(exe), *map(str, args)], env={**self.env, **dict(env)}, timeout=60)
        self.assertEqual(r.returncode, code, self.messages())
        return self.messages()

    def used(self):
        self.assertEqual((self.base / "answers.txt").read_text().strip(), "", "unused answers: " + self.messages())

    def wait(self, condition, what):
        for _ in range(200):
            if condition():
                return
            time.sleep(0.1)
        self.fail(f"{what}: {self.messages()}")

    def publish(self, version, setup, **change):
        data = setup.read_bytes()
        (self.web / build.NAME).write_bytes(data)
        asset = {"name": build.NAME, "digest": "sha256:" + sha(data),
                 "browser_download_url": f"{self.github}/kaminosekai54/kingdom-access/releases/download/v{version}/{build.NAME}", **change}
        (self.web / "latest").write_text(json.dumps({"tag_name": "v" + version, "assets": [asset]}))

    def installed(self, version):
        self.assertEqual(self.read(f"{MOD}/KingdomAccess.Core.dll"), f"core {version}")
        self.assertEqual(self.read(f"{MOD}/installed-files.txt").split()[0], version)
        self.assertTrue((self.game / MOD / build.NAME).exists())
        self.assertFalse((self.game / "KingdomAccess-temp").exists())

    # ------------------------------------------------------------ tests

    def test_new_player(self):
        """Nothing is there: one choice installs everything; then everything can go away."""
        before = self.tree()
        said = self.run_setup(self.v1, code=1)  # closing the window changes nothing
        self.assertRegex(said, "Installer le mod|Install the mod")
        self.assertNotRegex(said, "Désinstaller|Uninstall")
        self.assertEqual(self.tree(), before)
        said = self.run_setup(self.v1, answers=["0"])
        self.assertRegex(said, "premier démarrage est plus long|first start is longer")
        self.installed("0.1.0")
        self.assertEqual(self.read("winhttp.dll"), "good winhttp")
        self.assertEqual(self.declared(), ("0.1.0", str(self.game)))
        self.assertTrue((self.steam / "Kingdom Access Setup.lnk").exists())
        self.assertFalse((self.game / "BepInEx/KingdomAccess-backups").exists())
        # What the game and BepInEx write later.
        self.put("BepInEx/interop/a.dll")
        self.put("BepInEx/LogOutput.log")
        self.put("BepInEx/config/BepInEx.cfg")
        self.put(CFG, "mine")
        self.run_setup(self.v1, answers=["2", "OK", "Yes", "Yes"])
        self.used()
        self.assertEqual(self.tree(), before)
        self.assertFalse((self.game / "BepInEx").exists())
        self.assertIsNone(self.declared())
        self.assertFalse((self.steam / "Kingdom Access Setup.lnk").exists())

    def test_wrong_loader_other_mods(self):
        """An old or broken BepInEx is replaced and set aside; other mods, settings and replaced sounds stay."""
        for n, version in enumerate(("6.0.0-be.752+x", "6.0.0-be.794+x", "6.0.0-be.793+official")):
            with self.subTest(version):
                self.put("BepInEx/core/BepInEx.Core.dll", core_dll(self.base, version))
                self.put("BepInEx/core/leftover.dll", "old")
                self.put("BepInEx/interop/a.dll", "old")
                self.put("winhttp.dll", "old winhttp")
                self.put("BepInEx/plugins/Other.dll", "other")
                self.put("BepInEx/config/other.cfg", "other")
                self.run_setup(self.v1, "--quiet")
                self.installed("0.1.0")
                self.assertEqual(self.read("winhttp.dll"), "good winhttp")
                self.assertIsNone(self.read("BepInEx/core/leftover.dll"))
                self.assertFalse((self.game / "BepInEx/interop").exists())
                self.assertEqual(self.read("BepInEx/plugins/Other.dll"), "other")
                backups = sorted((self.game / "BepInEx/KingdomAccess-backups").iterdir())
                self.assertEqual(len(backups), n + 1)
                self.assertEqual((backups[-1] / "winhttp.dll").read_text(), "old winhttp")
                self.assertEqual((backups[-1] / "BepInEx/core/leftover.dll").read_text(), "old")
                time.sleep(1)  # one backup folder per second
        self.put(CFG, "mine")
        self.put(f"{MOD}/Sounds/dawn.wav", "my dawn")
        said = self.run_setup(self.v1, "--uninstall", answers=["OK", "No"])
        self.used()
        self.assertRegex(said, "d’autres mods|other mods")
        self.assertEqual(self.read("winhttp.dll"), "good winhttp")
        self.assertEqual(self.read(CFG), "mine")
        self.assertEqual([f.name for f in (self.game / MOD).rglob("*") if f.is_file()], ["dawn.wav"])
        # Installed again: the sound of the player is still there.
        self.run_setup(self.v2, "--quiet")
        self.installed("0.2.0")
        self.assertEqual(self.read(f"{MOD}/Sounds/dawn.wav"), "my dawn")

    def test_newer_loader_kept(self):
        self.put("BepInEx/core/BepInEx.Core.dll", core_dll(self.base, "6.0.0-be.801+x"))
        self.put("winhttp.dll", "newer")
        self.assertRegex(self.run_setup(self.v1, code=1), "Elle sera gardée|It will be kept")
        self.run_setup(self.v1, "--quiet")
        self.installed("0.1.0")
        self.assertEqual(self.read("winhttp.dll"), "newer")

    def test_loader_unavailable(self):
        """No internet, or a damaged archive: nothing changes. The archive beside the installer works without internet."""
        before = self.tree()
        offline = {"KA_GITHUB": "http://127.0.0.1:9"}
        self.assertRegex(self.run_setup(self.v1, answers=["0"], env=offline, code=1), "Rien n’a été changé|Nothing was changed")
        self.assertEqual(self.tree(), before)
        (self.web / "loader.zip").write_bytes(b"damaged")
        self.assertRegex(self.run_setup(self.v1, answers=["0"], code=1), "abîmé|damaged")
        self.assertEqual(self.tree(), before)
        alone = self.base / "usb"
        alone.mkdir()
        shutil.copy(self.v1, alone)
        shutil.copy(self.shared / "loader.zip", alone / LOADER_ZIP)
        self.run_setup(alone / build.NAME, answers=["0"], env=offline)
        self.installed("0.1.0")

    def test_mod_copied_by_hand(self):
        """Installed from the zip, version unknown: replaced, and a sound that differs is set aside."""
        self.put(f"{MOD}/KingdomAccess.Core.dll", "core 0.0.9")
        self.put(f"{MOD}/Sounds/dawn.wav", "maybe mine")
        self.put(CFG, "mine")
        said = self.run_setup(self.v1, answers=["1"])
        self.assertRegex(said, "version inconnue|unknown version")
        self.installed("0.1.0")
        self.assertEqual(self.read(f"{MOD}/Sounds/dawn.wav"), "dawn 0.1.0")
        kept = list((self.game / "BepInEx/KingdomAccess-backups").rglob("dawn.wav"))
        self.assertEqual([f.read_text() for f in kept], ["maybe mine"])
        self.assertEqual(self.read(CFG), "mine")
        # Uninstalled without its list of files.
        (self.game / MOD / "installed-files.txt").unlink()
        self.run_setup(self.v1, "--uninstall", "--quiet")
        self.assertFalse((self.game / MOD).exists())
        self.assertEqual(self.read(CFG), "mine")

    def test_find_game(self):
        """Not in Steam: Epic list, search on the disks, wrong file, several copies."""
        shutil.rmtree(self.game)
        disk = self.base / "Disk"
        self.game = self.make_game(disk / "a/b/My games/KTC")
        (disk / "decoy").mkdir()
        (disk / "decoy/KingdomTwoCrowns.exe").write_text("")
        env = {"KA_DISKS": str(disk), "KA_EPIC": str(self.base / "Epic")}
        said = self.run_setup(self.v1, answers=["0", "1", str(disk / "decoy/KingdomTwoCrowns.exe"), "0"], env=env)
        self.used()
        self.assertRegex(said, "ne contient pas le jeu|does not hold the game")
        self.installed("0.1.0")
        # Remembered, although no shop knows it.
        self.assertIn(str(self.game), self.run_setup(self.v1, env=env, code=1))
        self.run_setup(self.v1, "--uninstall", "--quiet")
        # Epic and Steam both have it: the player chooses.
        epic, steam = self.game, self.make_game(self.steam / "steamapps/common/Other name")
        (self.steam / "steamapps/appmanifest_701160.acf").write_text('"AppState"\n{\n\t"installdir"\t\t"Other name"\n}')
        lists = self.base / "Epic/EpicGamesLauncher/Data/Manifests"
        lists.mkdir(parents=True)
        (lists / "A.item").write_text(json.dumps({"InstallLocation": str(epic)}))
        self.run_setup(self.v1, answers=["0", "1"], env=env)
        self.used()
        self.assertTrue((epic / MOD).exists() and not (steam / "BepInEx").exists())

    def test_update_asked(self):
        self.run_setup(self.v1, "--quiet")
        self.put(CFG, "mine")
        self.put(f"{MOD}/Sounds/dawn.wav", "my dawn")
        self.put(f"{MOD}/Lang/en.json", "my words")
        same = "n’a pas changé|has not changed"
        self.assertRegex(self.run_setup(self.v1, answers=["0"], code=1), "aucune version du mod|no version of the mod")
        self.publish("0.1.0", self.v1)
        self.assertRegex(self.run_setup(self.v1, answers=["0"], code=1), "est à jour|up to date")
        self.publish("0.0.9", self.v1)
        self.assertRegex(self.run_setup(self.v1, answers=["0"], code=1), "plus récente que celle de GitHub|newer than the one on GitHub")
        # Refused: damaged, no fingerprint, another address. Offline: said. The installed version stays each time.
        for change in ({"digest": "sha256:" + "0" * 64}, {"digest": None}, {"browser_download_url": f"{self.github}/other/repo/releases/download/v0.2.0/{build.NAME}"}, {"name": "x.exe"}):
            self.publish("0.2.0", self.v2, **change)
            self.assertRegex(self.run_setup(self.v1, answers=["0"], code=1), same)
            self.installed("0.1.0")
        self.publish("0.2.0", self.v2)
        self.assertRegex(self.run_setup(self.v1, answers=["0"], code=1, env={"KA_GITHUB": "http://127.0.0.1:9"}), "GitHub ne répond pas|GitHub does not answer")
        # A file that cannot be replaced: the old version comes back whole.
        before = self.tree()
        lock = subprocess.Popen(["powershell", "-NoProfile", "-Command", f"$f=[IO.File]::Open('{self.game / MOD / 'KingdomAccess.Core.dll'}','Open','Read','Read');'locked';Start-Sleep 60"], stdout=subprocess.PIPE)
        lock.stdout.readline()
        self.assertRegex(self.run_setup(self.v1, answers=["0"], code=1), "n’a pas marché|did not work")
        lock.kill()
        lock.wait()
        lock.stdout.close()
        self.assertEqual(self.tree(), before)
        # From the installed program itself, as from the Start menu: a temporary copy replaces it.
        self.run_setup(self.game / MOD / build.NAME, answers=["0"])
        self.wait(lambda: "terminée" in self.messages() or "finished" in self.messages(), "update")
        self.installed("0.2.0")
        self.assertEqual(self.declared()[0], "0.2.0")
        self.assertEqual((self.read(CFG), self.read(f"{MOD}/Sounds/dawn.wav"), self.read(f"{MOD}/Lang/en.json")), ("mine", "my dawn", "en 0.2.0"))
        self.assertEqual([f.read_text() for f in (self.game / "BepInEx/KingdomAccess-backups").rglob("en.json")], ["my words"])
        self.assertIsNone(self.read(f"{MOD}/old-file.txt"))
        # An older file never offers to go back.
        self.assertNotRegex(self.run_setup(self.v1, code=1), "Réparer|Repair|de ce fichier|from this file")

    def test_update_in_background(self):
        """Started by the mod: waits for the game to be closed, shows nothing."""
        self.run_setup(self.v1, "--quiet")
        self.publish("0.2.0", self.v2)
        shutil.copy(pathlib.Path(os.environ["WINDIR"]) / "System32/ping.exe", self.base / f"g{self.key}.exe")
        playing = subprocess.Popen([str(self.base / f"g{self.key}.exe"), "-n", "60", "127.0.0.1"], stdout=subprocess.DEVNULL)
        env, exe, status = {"KA_PROCESS": f"g{self.key}"}, self.game / MOD / build.NAME, f"{MOD}/update-status.txt"
        try:
            self.assertEqual(self.run_setup(exe, "--auto", env=env), "")
            self.assertEqual(self.read(status), "pending 0.2.0")
            time.sleep(2)
            self.run_setup(exe, "--auto", env=env)  # the game started again: one update at a time
            time.sleep(1)
            self.assertEqual(self.read(f"{MOD}/KingdomAccess.Core.dll"), "core 0.1.0")
            self.run_setup(self.v1, "--quiet", env=env, code=1)  # never while the game runs
        finally:
            playing.kill()
            playing.wait()
        self.wait(lambda: self.read(status) == "installed 0.2.0 0.1.0", "background update")
        self.installed("0.2.0")
        self.assertEqual(self.messages(), "")
        # Up to date, offline, or a build of the developer: nothing happens.
        self.run_setup(exe, "--auto")
        self.run_setup(exe, "--auto", env={"KA_GITHUB": "http://127.0.0.1:9"}, code=1)
        self.publish("0.3.0", self.v2)
        self.put(f"{MOD}/KingdomAccess.Core.dll", "developer build")
        self.run_setup(exe, "--auto", code=1)
        self.assertEqual(self.read(f"{MOD}/KingdomAccess.Core.dll"), "developer build")
        self.assertEqual(self.messages(), "")

    def test_uninstall_from_windows(self):
        """The command that Windows runs, from inside the folder to remove."""
        self.run_setup(self.v1, "--quiet")
        self.put(CFG, "mine")
        self.run_setup(self.game / MOD / build.NAME, "--uninstall", "--quiet")
        self.wait(lambda: self.declared() is None, "uninstall")
        self.assertFalse((self.game / MOD).exists() or (self.game / "winhttp.dll").exists())
        self.assertEqual(self.read(CFG), "mine")


if __name__ == "__main__":
    unittest.main(verbosity=2)
