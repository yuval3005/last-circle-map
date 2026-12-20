import argparse
import ipaddress
import json
import math
import os
import shutil
import socket
import subprocess
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit


ROOT = Path(__file__).resolve().parent
MAP = ROOT / "maps" / "lastcircle-preview.map"
MAP_PATH = "/lastcircle-preview.map"
MAP_PORT = 28038


class MapHandler(BaseHTTPRequestHandler):
    def do_GET(self):
        self.serve_map(send_body=True)

    def do_HEAD(self):
        self.serve_map(send_body=False)

    def serve_map(self, send_body):
        if urlsplit(self.path).path != MAP_PATH:
            self.send_error(404)
            return
        try:
            with MAP.open("rb") as map_file:
                size = MAP.stat().st_size
                self.send_response(200)
                self.send_header("Content-Type", "application/octet-stream")
                self.send_header("Content-Length", str(size))
                self.end_headers()
                if send_body:
                    shutil.copyfileobj(map_file, self.wfile)
        except OSError as error:
            self.log_error("Map transfer failed: %s", error)
            if not self.wfile.closed:
                self.close_connection = True


def serve(bind):
    if not MAP.is_file():
        raise FileNotFoundError(f"Map not found: {MAP}")
    with ThreadingHTTPServer((bind, MAP_PORT), MapHandler) as server:
        print(f"Serving only {MAP.name} on {bind}:{MAP_PORT}. Press Ctrl+C to stop.", flush=True)
        try:
            server.serve_forever()
        except KeyboardInterrupt:
            print("\nMap server stopped.")


def prepare_warzone(version=2):
    if version not in (2, 3, 4):
        raise ValueError("Unsupported warzone version.")
    map_name = f"lastcircle-warzone-v{version}.map"
    data_name = f"LastCircleWarzoneV{version}"
    source = ROOT.parent / "RoundMap"
    arena = source / "LastCircleArena.cs"
    loot = source / f"WarzoneV{version}" / f"{data_name}.json"
    if not arena.is_file() or not loot.is_file():
        raise FileNotFoundError(f"The generated warzone v{version} plugin and loot data are missing.")
    if f'"{map_name}"' not in arena.read_text(encoding="utf-8"):
        raise ValueError(f"The arena plugin does not support the warzone v{version} map.")
    data = json.loads(loot.read_text(encoding="utf-8"))
    if not isinstance(data, dict):
        raise ValueError("Generated warzone loot data must be a JSON object.")
    if (
        data.get("MapName") != map_name
        or data.get("WorldSize") != 6000
        or data.get("OpeningPvpRadius") != 200
        or data.get("CenterRadius") != 250
        or data.get("BuildingCount") != (24 if version == 4 else 12)
        or not isinstance(data.get("Crates"), list)
        or len(data["Crates"]) != 48
    ):
        raise ValueError("Generated warzone settings do not match the requested dimensions.")
    if version in (3, 4):
        rotations = data.get("CrateRotations")
        building_ids = data.get("CrateBuildingIds")
        if not isinstance(rotations, list) or len(rotations) != 48 or not isinstance(building_ids, list) or len(building_ids) != 48:
            raise ValueError("Warzone v3 requires building IDs and rotations for all 48 crates.")
        for position, rotation, building_id in zip(data["Crates"], rotations, building_ids):
            if (
                not isinstance(position, dict)
                or any(isinstance(position.get(axis), bool) or not isinstance(position.get(axis), (int, float))
                       or not math.isfinite(position[axis]) for axis in ("x", "y", "z"))
                or position["x"] ** 2 + position["z"] ** 2 > 250 ** 2
                or not 0 <= position["y"] <= (10 if version == 4 else 7)
                or isinstance(rotation, bool) or not isinstance(rotation, (int, float))
                or not math.isfinite(rotation) or not 0 <= rotation < 360
                or isinstance(building_id, bool) or not isinstance(building_id, int)
                or not 0 <= building_id <= 0xFFFFFFFF or (version == 3 and building_id == 0)
            ):
                raise ValueError("Warzone v3 contains an invalid authored loot site.")
    config_path = ROOT / "carbon" / "configs" / "LastCircle.json"
    config = json.loads(config_path.read_text(encoding="utf-8"))
    if not isinstance(config, dict):
        raise ValueError("Last Circle mode settings must be a JSON object.")
    radius_fraction = config.get("MapRadiusFraction", 0.72)
    if (isinstance(radius_fraction, bool) or not isinstance(radius_fraction, (int, float))
            or not math.isfinite(radius_fraction) or not 0.1 < radius_fraction <= 1):
        raise ValueError("Last Circle MapRadiusFraction is invalid.")
    fraction = data["OpeningPvpRadius"] / (data["WorldSize"] * radius_fraction)
    ends = config.get("DayEndRadiusFractions")
    if (
        not isinstance(ends, list)
        or len(ends) != 4
        or any(isinstance(value, bool) or not isinstance(value, (int, float)) or not math.isfinite(value) for value in ends)
        or not fraction < ends[0]
        or any(current <= previous for previous, current in zip(ends, ends[1:]))
        or ends[-1] != 1
    ):
        raise ValueError("Current Last Circle day settings cannot support the warzone opening radius.")
    # Exclusive port ownership prevents deploying settings over a running preview.
    with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as guard:
        guard.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
        try:
            guard.bind(("0.0.0.0", 28035))
        except OSError as error:
            raise RuntimeError(f"Cannot reserve UDP 28035; stop the preview before switching maps: {error}") from error
        backup = config_path.with_name(f"LastCircle.before-warzone-v{version}.json")
        if not backup.exists():
            shutil.copy2(config_path, backup)
        config["InitialRadiusFraction"] = fraction
        temporary = config_path.with_suffix(f".warzone-v{version}.tmp")
        temporary.write_text(json.dumps(config, indent=2) + "\n", encoding="utf-8")
        os.replace(temporary, config_path)
        shutil.copy2(arena, ROOT / "carbon" / "plugins" / "LastCircleArena.cs")
        shutil.copy2(loot, ROOT / "carbon" / "data" / f"{data_name}.json")
    print(f"Warzone v{version} prepared: 6000m world, 200m opening PvP radius, 75 slots.", flush=True)


def launch(no_eac=False, town=False, warzone=False, warzone_v3=False, warzone_v4=False):
    warzone = warzone or warzone_v3 or warzone_v4
    map_name = "lastcircle-warzone-v4.map" if warzone_v4 else "lastcircle-warzone-v3.map" if warzone_v3 else "lastcircle-warzone-v2.map"
    tailscale_ip = None
    if no_eac:
        executable = shutil.which("tailscale") or r"C:\Program Files\Tailscale\tailscale.exe"
        status_result = subprocess.run(
            [executable, "status", "--json"], capture_output=True, text=True, check=True
        )
        status = json.loads(status_result.stdout)
        if status.get("BackendState") != "Running" or not status.get("Self", {}).get("Online"):
            raise RuntimeError("Tailscale must be connected for the EAC-disabled test.")
        for address in status.get("TailscaleIPs", []):
            ip = ipaddress.ip_address(address)
            if ip.version == 4 and ip in ipaddress.ip_network("100.64.0.0/10"):
                tailscale_ip = str(ip)
                break
        if tailscale_ip is None:
            raise RuntimeError("No Tailscale IPv4 address found; refusing EAC-disabled launch.")

    url = input("Public HTTPS direct-download URL for the map: ").strip()
    try:
        parsed = urlsplit(url)
        if parsed.scheme != "https" or not parsed.hostname or parsed.username or parsed.password or parsed.fragment:
            raise ValueError
        parsed.port
    except ValueError:
        raise ValueError("Enter a valid HTTPS map URL without credentials or a fragment.") from None
    if warzone and not parsed.path.endswith("/" + map_name):
        raise ValueError(f"This launcher requires an HTTPS URL ending in /{map_name}.")
    if not warzone and parsed.path.endswith(("/lastcircle-warzone-v2.map", "/lastcircle-warzone-v3.map", "/lastcircle-warzone-v4.map")):
        raise ValueError("Use the matching warzone launcher for this map and its opening PvP settings.")
    if town and not parsed.path.endswith("/lastcircle-town-v1.map"):
        raise ValueError("Native town requires an HTTPS URL ending in /lastcircle-town-v1.map.")
    if town and not (ROOT / "carbon" / "data" / "LastCircleNativeTown.json").is_file():
        raise FileNotFoundError("Native town loot data is missing; refusing launch.")

    plugin = ROOT / "carbon" / "plugins" / "LastCircleAccess.cs"
    if not plugin.is_file():
        raise FileNotFoundError("LastCircleAccess plugin is missing; refusing online launch.")
    ids = [part.strip() for part in input("SteamID64s allowed to join, separated by commas: ").split(",")]
    if not ids or any(len(value) != 17 or not value.isascii() or not value.isdigit() for value in ids):
        raise ValueError("Enter one or more 17-digit SteamID64s separated by commas.")
    if warzone:
        prepare_warzone(4) if warzone_v4 else prepare_warzone(3) if warzone_v3 else prepare_warzone()

    env = os.environ.copy()
    env.pop("LAST_CIRCLE_ARENA_LAYOUT", None)
    if town or warzone:
        env["LAST_CIRCLE_ARENA_LAYOUT"] = "native-town"
    env["LAST_CIRCLE_ACCESS_MODE"] = "online"
    env["LAST_CIRCLE_ALLOWED_STEAM_IDS"] = ",".join(ids)
    print("Keep the router port closed until the access plugin has loaded and access has been tested.", flush=True)
    print("If the plugin unloads or fails, the allowlist will not protect the server.", flush=True)
    command = [
        str(ROOT / "RustDedicated.exe"),
        "-batchmode",
        "+server.port", "28035",
        "+server.queryport", "28036",
        "+server.levelurl", url,
        "+server.identity", "last_circle_round_preview",
        "+server.hostname", "Last Circle Round Map Preview",
        "+server.maxplayers", "75" if warzone else "10",
        "+server.saveinterval", "300",
    ]
    if no_eac:
        command.extend([
            "-insecure",
            "+server.ip", "0.0.0.0",
            "+server.encryption", "0",
            "+server.strictauth_steam", "true",
        ])
        print("EAC disabled for this private test; Steam authentication remains enabled.", flush=True)
        print("Server listens on all local interfaces so Steam can use the normal internet route.", flush=True)
        print("Keep public router forwards removed; use Tailscale and keep the allowlist loaded.", flush=True)
        print(f"Connect through Tailscale: client.connect {tailscale_ip}:28035", flush=True)
    result = subprocess.run(command, cwd=ROOT, env=env, check=False)
    if result.returncode:
        raise RuntimeError(f"Rust server exited with code {result.returncode}.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Run the separate Last Circle online preview.")
    parser.add_argument("action", choices=("map", "server"))
    parser.add_argument("--bind", default="0.0.0.0", help="Map server bind address")
    parser.add_argument("--no-eac", action="store_true", help="EAC-disabled game test using Tailscale")
    layouts = parser.add_mutually_exclusive_group()
    layouts.add_argument("--town", action="store_true", help="Use the baked native town map and matching loot data")
    layouts.add_argument("--warzone", action="store_true", help="Use the larger map and compact warzone v2")
    layouts.add_argument("--warzone-v3", action="store_true", help="Use the native 6000m base and corrected warzone v3")
    layouts.add_argument("--warzone-v4", action="store_true", help="Use the native 6000m base and the designed warzone v4")
    args = parser.parse_args()
    try:
        if args.action == "map":
            serve(args.bind)
        else:
            launch(no_eac=args.no_eac, town=args.town, warzone=args.warzone, warzone_v3=args.warzone_v3, warzone_v4=args.warzone_v4)
    except (OSError, ValueError, RuntimeError, subprocess.CalledProcessError) as error:
        parser.exit(1, f"Error: {error}\n")
