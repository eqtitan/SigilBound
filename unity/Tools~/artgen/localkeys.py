"""Local API keys for the art pipeline on a machine without the cloud proxy (the owner's laptop).

Order: the environment variable, then ~/.sigilbound/art-keys.env (written by tools/art-setup.ps1, outside the
repo), then the placeholder the cloud proxy replaces. Values are never printed.
"""
import os

KEY_FILE = os.path.join(os.path.expanduser("~"), ".sigilbound", "art-keys.env")


def get(name, placeholder="proxy-injected"):
    v = os.environ.get(name)
    if not v and os.path.exists(KEY_FILE):
        with open(KEY_FILE, encoding="utf-8") as f:
            for line in f:
                if line.startswith(name + "="):
                    v = line.split("=", 1)[1].strip().strip("'\"")
    return v or placeholder
