"""Build a private two-client source handoff, not a playable or publicly hosted game."""
import argparse
from pathlib import Path

import package


# Never recurse through Art, Playtest, Tools or Tests. These trees can contain prior
# exports, dependency installs, working copies, save fixtures and machine state.
INPUTS = {
    '': 'PLAY.cmd',
    'Art': 'Anchors/fleet.json Insignia/framed.svg Insignia/SolarCutthroats.ico Locked/approved.json ShipLOD/metrics.json',
    'Art/Foley': 'build_foley.py check_foley.py',
    'Art/Harbor': 'forge.py raiders.py anchorage.py market.py verify.py',
    'Art/Harbor/Renders': 'Lineup.png Port.png Market.png Web-Lineup.png Web-Port.png Web-Market.png Harbor.jpg',
    'Art/Shipyard': ('build.py carving.py cutaway.py exchange.py forge.py hull.py paint.py quarter.py rig.py '
                     'catalog.json studio.py check_source.py'),
    'Art/Heraldry': ('02/proof.py 02/proof.png 05/check.py 05/render.py 05/proof.png 10/fit.py '
                     '10/proof.py 10/proof.png 24/test_fit.py 24/proof.py 24/composite.png'),
    'Art/HullPortraits': 'engrave.py',
    'Art/Harbor/Web': 'Captain.glb Officer.glb Crew.glb Port.glb Market.glb',
    'Playtest': 'build.mjs stage-paths.mjs package.json package-lock.json',
    'Playtest/Host': 'Bridge.cs Harbour.cs Program.cs Cutthroats.csproj',
    'Playtest/src': ('index.html style.css PoseRig.js assets.js audio.js berth.js breach-fx.js canvas-wind.js '
                     'cloth-hit.js crests.js cutter.js earthshine.js eclipse.js fencing.js firmament.js flight.js gallery.js globe-pose.js '
                     'grapnels.js heraldry.js hud.js intercept-field.js livery.js lodes.js manometer.js motion.js '
                     'optics.js orrery.js pcm.js placards.js salvos.js sampler.js ships.js slipstream.js stage.js '
                     'stall-signs.js stations.js wakes.js wreckage.js'),
    'Playtest/qa': 'menu.mjs private.mjs prize.mjs voyage.mjs',
    'Tools': 'Build-Flight.cmd package.py developer_kit.py Harbour/HOST.cmd Preflight/CHECK.cmd Rendering/verify.py',
    'Tools/FleetProof': 'rebuild.py',
    'Tools/ShipLOD': 'atlas.py build.py canvas.py fleet.py raster.py reduce.py Stage.py',
    'Tools/Heraldry': 'README.md catalog.mjs compile.py',
    'Tools/Fitout': 'Export.cs Fitout.csproj',
    'Tools/UnityReady': 'README.md READY.cmd ready.py',
    'Tools/PlayerSmoke': 'README.md run.py',
    'Tests/Simulation': ('Simulation.csproj AwayTeam.cs Boarding.cs Checks.cs Damage.cs FleetLife.cs Flight.cs '
                         'Gunnery.cs LaunchClearance.cs Salvage.cs Squadron.cs WeatherDeck.cs'),
    'Tests/Session': 'DeckChecks.cs LobbyChecks.cs Session.csproj',
    'Tests/Harbour': 'Harbour.csproj NuGet.Config global.json Match.cs Tcp.cs party.mjs',
    'Tests/RedWatch': 'Watch.csproj Watch.cs browser.mjs aa-test.mjs',
    'Tests/Trials': 'Program.cs Trials.csproj',
    'Tests/UnityReady': 'test_ready.py',
    'Tests/PlayerSmoke': 'EditorGuard.cs ProbeContract.cs check.py test_capture.py test_smoke.py',
    'Tests/Rendering': 'EditorContract.cs FlightContract.cs ImportContract.cs RuntimeContract.cs',
    'Tests/PortProof': 'README.md controls.py owned.py player.mjs restart.mjs run.py voyages.py test_voyages.py',
    'Tests/BattleRead': 'README.md check.py observe.mjs',
    'Tests/BroadsideCrew': 'Battle.cs',
    'Tests/GunSignal': 'README.md GunSignal.csproj Trial.cs check.py crew.mjs',
    'Tests/TriggerGuard': 'README.md TriggerGuard.csproj Trial.cs check.py click.mjs trace.py',
    'Tests/GuidePack': 'README.md card.py check.py controls.py offline.mjs',
    'Tests/Flight': 'loopback.py',
    'Tests/Reembark': 'snapshot.mjs solo.mjs',
    'Tests/SourceKit': 'check.py test_rebuild.py',
    'Tests/Heraldry': 'Contract.cs fixture.py managed.py test_heraldry.py web.mjs',
    'Tests/Umbra': 'Circuit.cs Circuit.csproj global.json NuGet.Config sun.mjs voyage.mjs',
    'Tests/Binnacle': 'Party.cs Party.csproj global.json NuGet.Config deck.mjs party.mjs range.mjs',
    'Tests/DeckShade': 'bench.mjs',
    'Tests/Sextant': 'scope.mjs visibility.mjs twins.mjs',
    'Tests/Fitout': 'FitoutChecks.csproj Program.cs Battery.cs Cabin.cs Geometry.cs Views.cs Weather.cs',
    'Tests/HullPortraits': 'check.py parity.py sheet.py',
}


def inputs():
    for directory, names in INPUTS.items():
        for name in names.split():
            yield (Path(directory) / name).as_posix()
    for key in package.FLEET:
        yield f'Art/Shipyard/Source/{key}.blend'
        yield f'Art/Shipyard/Web/{key}.glb'
        yield f'Art/ShipLOD/Web/{key}.glb'
        yield f'Art/Heraldry/{key}/generate.py'
        yield f'Art/Heraldry/{key}/{key}.glb'
        for view in ('broadside','oblique'):
            yield f'Art/HullPortraits/{key}-{view}.png'
    for folder in ('02_keelwing', '05_silk_knife', '10_shearwater'):
        for view in ('Concept', 'plate', 'profile', 'front', 'stern', 'top'):
            yield f'Art/Locked/{folder}/{view}.jpg'
    for view in ('Concept', 'Aft-quarter', 'Bow', 'Broadside', 'Drive-detail', 'Overhead', 'Secondhand-Ghost', 'Stern'):
        yield f'Art/Locked/24_secondhand_ghost/{view}.jpg'


def collect():
    files = package.contents('Unity')
    # In an extraction the developer guide *is* START-HERE. Do not include the
    # live workspace's launcher page or a guide pointing to an unrelated build.
    guide = package.ROOT / 'DEVELOP.md'
    if not guide.exists():
        guide = package.ROOT / 'START-HERE.md'
    files['START-HERE.md'] = guide
    for name in inputs():
        if name in files:
            raise ValueError('Duplicate handoff input: ' + name)
        files[name] = package.ROOT / name
    for name, path in files.items():
        if path.resolve() != path.absolute() or not path.is_file() or not path.stat().st_size:
            raise ValueError('Missing, empty or redirected handoff input: ' + name)
    if not guide.read_text(encoding='utf-8').startswith('# Solar Cutthroats · Developer kit '):
        raise ValueError('Use the developer guide, not a player installation')
    meshes = {}
    for key in package.FLEET:
        for prefix, folder in (('', 'Shipyard'), ('lod/', 'ShipLOD')):
            meshes[f'Builds/Playtest/Flight/hull/{prefix}{key}.glb'] = files[f'Art/{folder}/Web/{key}.glb']
    package.verify_ships('Flight', meshes)
    return files


if __name__ == '__main__':
    cli = argparse.ArgumentParser(description=__doc__)
    cli.add_argument('--output', required=True, type=Path, help='new local ZIP file; existing outputs are preserved')
    dest = cli.parse_args().output
    if dest.suffix.lower() != '.zip' or dest.exists() or dest.is_symlink():
        cli.error('Choose an unused ZIP filename')
    package.archive(dest, collect())
