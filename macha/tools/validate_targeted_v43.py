# SPDX-License-Identifier: GPL-3.0-only
"""Focused live candidate validation on private saved tiles (stub host)."""
import argparse, datetime, os, shutil, subprocess, sys, tempfile
from pathlib import Path
from hashlib import sha256
from benchmark_v43 import IGNORE, run
from read_world_tiles import load,save_map
ROOT=Path(__file__).resolve().parents[1]

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument("--integration-only",action="store_true",help="Run only the two remaining integration cases; not full validation")
    args=parser.parse_args()
    if os.name!='nt':raise RuntimeError('Windows named-pipe validation requires Windows.')
    if subprocess.check_output(['zig','version'],text=True).strip()!='0.16.0':raise RuntimeError('Zig 0.16.0 required')
    world=Path((os.environ.get('WWORLD') or input('Drag a CLOSED local backup v326 .wld here: ')).strip().strip('"'))
    if world.suffix.lower()!='.wld':raise ValueError('Select a .wld file, not an export prefix.')
    logdir=ROOT/'logs'/('v43-live-mixed-'+datetime.datetime.now().strftime('%Y%m%d-%H%M%S-%f'));logdir.mkdir(parents=True);log=logdir/'validation.log'
    print('Private log:',log,flush=True)
    if args.integration_only:
        print('Integration-only continuation: earlier regression results are not rerun or certified by this command.',flush=True)
    else:
        for test in ('test_quickstart','test_junction_setup','test_mixed_composition','test_world_mixed'):
            run(ROOT,log,[sys.executable,'tools/'+test+'.py'])
    w,h,tiles,digest=load(world)
    with tempfile.TemporaryDirectory(prefix='WireWarp-live-mixed-') as tmp:
        stage=Path(tmp)/'source';stage.mkdir()
        for name in ('macha','WireWarp','tests','transport-tests','device-tests','backend-pipe-tests','live-mixed-tests'):
            shutil.copytree(ROOT.parent/name,stage/name,ignore=IGNORE)
        m=stage/'macha';tilemap=Path(tmp)/'private.tiles';save_map(tilemap,w,h,tiles)
        run(m,log,[sys.executable,'tools/aot_generate.py','--clear'])
        if not args.integration_only:
            for mode in ('ReleaseSafe','ReleaseFast'):
                run(m,log,['zig','test','src/DynamicSchedulerTests.zig','-O',mode])
            run(m,log,['zig','build','test','--release=fast','--summary','all'])
            run(m,log,['zig','build','--release=fast'])
            run(m,log,['dotnet','run','--project',stage/'backend-pipe-tests/BackendPipeSmoke.csproj','-c','Release','--',m/'zig-out/bin/macha.exe'])
            for project in ('tests/FrontendParity.csproj','transport-tests/TransportParity.csproj','device-tests/DeviceParity.csproj'):
                run(m,log,['dotnet','run','--project',stage/project,'-c','Release'])
        run(m,log,['dotnet','run','--project',stage/'live-mixed-tests/LiveMixed.csproj','-c','Release','--',tilemap,m,sys.executable])
        run(m,log,['dotnet','run','--project',stage/'live-mixed-tests/LiveMixed.csproj','-c','Release','--',tilemap,m,sys.executable,'--modules-only'])
    if sha256(world.read_bytes()).hexdigest()!=digest:raise ValueError('World changed during validation; close it and retry.')
    print('PASS: targeted single-runner lifecycle with actual C# runtime, Zig backend and named pipe on stub tiles. Not Terraria certification.')
    print('Next: compile updated mod, open the unmarked backup, run Setup.cmd, confirm mixed-v4.1 and exercise ordinary plus dynamic inputs.')
if __name__=='__main__':main()
