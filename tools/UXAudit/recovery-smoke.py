"""Exercise WPF recovery using a private checkpoint directory and disposable native app processes."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import time

from pywinauto import Application, Desktop


def wait(poll, timeout=24):
    limit = time.monotonic() + timeout
    while time.monotonic() < limit:
        try:
            result = poll()
            if result:
                return result
        except (LookupError, OSError):
            pass
        time.sleep(.2)
    raise RuntimeError("Timed out waiting for the native application")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("executable", type=Path)
    parser.add_argument("output", type=Path)
    args = parser.parse_args()
    root = args.output.resolve()
    recovery = root / f"recovery-{os.getpid()}"
    recovery.mkdir(parents=True)
    native = args.executable.resolve()
    env = {**os.environ, "DINO2_RECOVERY_DIRECTORY": str(recovery)}
    children = []

    def start():
        process = subprocess.Popen([str(native)], cwd=native.parent, env=env)
        children.append(process)
        app = Application(backend="uia").connect(process=process.pid, timeout=15)
        return process, app

    def modal(process, title):
        return wait(lambda: next((w for w in Desktop(backend="uia").windows(process=process.pid)
                                 if w.window_text() == title), None))

    def checkpoint_text():
        path = recovery / "4t.json"
        return json.loads(path.read_text(encoding="utf-8"))["fields"]["Bore"] if path.exists() else None

    try:
        process, app = start()
        window = app.window(title_re=r"Dino2 · .*")
        bore = window.child_window(auto_id="Field_Bore", control_type="Edit")
        bore.wait("visible enabled", timeout=18)
        bore.set_edit_text("88,7")
        start_wait = time.monotonic()
        wait(lambda: checkpoint_text() == "88,7")
        checkpoint_seconds = time.monotonic() - start_wait
        process.terminate()
        process.wait(12)

        restored_process, restored_app = start()
        restore = modal(restored_process, "Recuperar sesión")
        buttons = [x for x in restore.descendants(control_type="Button") if x.window_text() in ("Sí", "Si", "Yes")]
        if len(buttons) != 1:
            raise RuntimeError("Recovery confirmation is missing its affirmative action")
        buttons[0].invoke()
        restored = restored_app.window(title_re=r"Dino2 · .*")
        input_box = restored.child_window(auto_id="Field_Bore", control_type="Edit")
        wait(lambda: input_box.get_value() == "88,7")
        restored.capture_as_image().save(root / "T11-recuperado.png")

        restored.type_keys("%{F4}")
        confirm = modal(restored_process, "Cambios sin guardar")
        names = {button.window_text() for button in confirm.descendants(control_type="Button")}
        assert {"Guardar", "No guardar", "Cancelar"} <= names
        confirm.child_window(title="Cancelar", control_type="Button").invoke()
        wait(lambda: input_box.get_value() == "88,7")
        assert restored_process.poll() is None
        (root / "recuperacion-nativa.json").write_text(json.dumps({
            "checkpoint_seconds": checkpoint_seconds, "forced_process_exit": True,
            "restored_bore": "88,7", "cancelled_close_preserved_document": True
        }, indent=2), encoding="utf-8")
    finally:
        for process in children:
            if process.poll() is None:
                process.terminate()
                process.wait(12)


if __name__ == "__main__":
    main()
