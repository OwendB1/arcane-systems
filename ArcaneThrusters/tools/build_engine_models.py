"""Compile the exposed and hull Shuttle Main meshes and validate them with the game importer."""

import argparse
import math
import shutil
import subprocess
from functools import partial
from pathlib import Path
from tempfile import TemporaryDirectory

from build_tank_models import MOD, compile_models, prepare_tools


def check_engine(dummies, grid, family, mount):
    rows = {
        name: tuple(map(float, values.split(",")))
        for name, values, _ in (line.split("\t") for line in dummies.splitlines())
    }
    # Native MWM axes after the SEUT transform. Exhaust positions are in metres.
    half, lip, diameter, centers = 1.25, 1.231, 1.14, [(0, 0)]
    port = "detector_conveyor_small_inlet"
    expected = {port: (-1, 0, 0, 0, 0, 0, 1, 0, 0, 1, 0, 0, 0, 0, half, 1)}
    for i, (x, y) in enumerate(centers, 1):
        expected[f"thruster_flame_{i:02}"] = (
            diameter,
            0,
            0,
            0,
            0,
            diameter,
            0,
            0,
            0,
            0,
            diameter,
            0,
            x,
            y,
            -lip,
            1,
        )
    assert rows.keys() >= expected.keys(), rows.keys()
    assert {key for key in rows if key.startswith(("thruster_flame", "detector_conveyor"))} == set(expected)
    for key, matrix in expected.items():
        actual = rows[key]
        assert len(actual) == 16 and all(
            math.isclose(a, b, abs_tol=0.0001) for a, b in zip(actual, matrix)
        ), (key, actual)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "--family", choices=("shuttle",), help="Build both mounts of one family"
    )
    parser.add_argument("--mount", choices=("open", "hull"), help="Build only the selected mounting style")
    args = parser.parse_args()
    families = (
        ("shuttle", "small", "DualModeThrusterSG", ("arcane-shuttle-nozzle", "arcane-shuttle-hull")),
    )
    with TemporaryDirectory(prefix="arcane-engine-build-") as tmp:
        work = Path(tmp)
        builder, probe = prepare_tools(work)
        textures = Path("Textures/Models/ArcaneThrusters")
        shutil.copytree(MOD / "assets" / textures, work / textures)
        assets = list((work / textures).glob("*.dds"))
        for family, grid, subtype, blends in families:
            if args.family and family != args.family:
                continue
            for blend, mount, suffix in zip(blends, ("open", "hull"), ("", "_Hull")):
                if args.mount and mount != args.mount:
                    continue
                subprocess.run(
                    [
                        "blender",
                        "-b",
                        str(MOD / "assets" / (blend + ".blend")),
                        "--python-exit-code",
                        "1",
                        "-P",
                        str(MOD / "assets/export_shuttle_engines.py"),
                        "--",
                        str(work),
                    ],
                    check=True,
                )
                assets.extend(
                    compile_models(
                        work,
                        grid,
                        builder,
                        probe,
                        "ArcaneThrusters_" + subtype + suffix,
                        partial(check_engine, family=family, mount=mount),
                    )
                )
        for asset in assets:
            target = MOD / "src" / asset.relative_to(work)
            target.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(asset, target)
        print(f"Installed {sum(p.suffix == '.mwm' for p in assets)} validated engine models.")


if __name__ == "__main__":
    main()
