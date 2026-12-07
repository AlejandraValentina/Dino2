"""Capture the project tree, inspector search and integrated 2T view in the native portable."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import time

from pywinauto import Application, Desktop
import win32con
import win32gui


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("portable", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    output = args.output.resolve()
    native = args.portable.resolve()
    private = output / f"ui-snapshot-{os.getpid()}"
    env = {**os.environ, "DINO2_RECOVERY_DIRECTORY": str(private)}
    process = subprocess.Popen([str(native)], cwd=native.parent, env=env)
    second = None
    third = None
    try:
        app = Application(backend="uia").connect(process=process.pid, timeout=20)
        root = app.window(title_re=r"Dino2 · .*")
        root.wait("visible enabled", timeout=20)
        root.child_window(auto_id="ShowTreeButton", control_type="Button").invoke()
        query = root.child_window(auto_id="ParameterQuery", control_type="Edit")
        query.wait("visible enabled", timeout=10)
        query.set_edit_text("compresión")
        time.sleep(.5)
        matches = [x.window_text() for x in root.descendants(control_type="TreeItem")]
        assert any("compresión" in name.lower() for name in matches)
        root.capture_as_image().save(output / "portatil-inspector-4t.png")
        root.child_window(auto_id="ShowTopologyButton", control_type="Button").invoke()
        time.sleep(.3)
        assert root.child_window(title="Admisión", control_type="Button").exists(timeout=6)
        root.capture_as_image().save(output / "portatil-esquema-4t.png")
        root.child_window(title="Motor 2T", control_type="ListItem").select()
        root.child_window(auto_id="ShowProjectButton", control_type="Button").invoke()
        root.child_window(title="Integrar editor", control_type="Button").invoke()
        time.sleep(.5)
        assert any("Referencia" in child.window_text() for child in root.descendants(control_type="Text"))
        root.capture_as_image().save(output / "portatil-proyecto-2t.png")
        checkpoint = private / "integrado-TwoStrokeProject.json"
        assert checkpoint.stat().st_size > 0
        process.terminate()
        process.wait(12)
        second = subprocess.Popen([str(native)], cwd=native.parent, env=env)
        again = Application(backend="uia").connect(process=second.pid, timeout=20).window(title_re=r"Dino2 · .*")
        again.wait("visible enabled", timeout=20)
        again.child_window(title="Motor 2T", control_type="ListItem").select()
        again.child_window(auto_id="ShowProjectButton", control_type="Button").invoke()
        for _ in range(40):
            confirm = next((w for w in Desktop(backend="win32").windows(process=second.pid)
                            if w.window_text() == "Proyecto"), None)
            if confirm is not None:
                win32gui.PostMessage(win32gui.GetDlgItem(confirm.handle, 6), win32con.BM_CLICK, 0, 0)
                break
            time.sleep(.25)
        else:
            raise RuntimeError("No apareció el diálogo de recuperación del proyecto 2T.")
        again.wait("enabled", timeout=12)
        assert any("Referencia" in child.window_text() for child in again.descendants(control_type="Text"))
        again.child_window(auto_id="ShowTreeButton", control_type="Button").invoke()
        win32gui.PostMessage(again.handle, win32con.WM_CLOSE, 0, 0)
        for _ in range(40):
            closing = next((w for w in Desktop(backend="win32").windows(process=second.pid)
                            if w.window_text() == "Cambios sin guardar"), None)
            if closing is not None:
                accessible = Application(backend="uia").connect(process=second.pid).window(handle=closing.handle)
                accessible.child_window(title="No guardar",control_type="Button").invoke()
                break
            time.sleep(.25)
        second.wait(12)
        layout = json.loads((private / "workspace-layout.json").read_text(encoding="utf-8"))
        assert layout["visible"] and layout["width"] >= 150
        third = subprocess.Popen([str(native)], cwd=native.parent, env=env)
        reopened = Application(backend="uia").connect(process=third.pid,timeout=20).window(title_re=r"Dino2 · .*")
        reopened.child_window(auto_id="ParameterQuery",control_type="Edit").wait("visible enabled",timeout=12)
        (output / "navegacion-nativa.json").write_text(json.dumps({
            "tree": True, "topology": True, "search": matches, "integrated_two_stroke": True, "integrated_recovery": True, "persisted_layout": True, "session": "UI Automation"
        }, ensure_ascii=False, indent=2), encoding="utf-8")
    finally:
        for child in (process,second,third):
            if child is not None and child.poll() is None:
                child.terminate()
                child.wait(12)


if __name__ == "__main__":
    main()
