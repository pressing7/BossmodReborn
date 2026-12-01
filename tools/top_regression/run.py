#!/usr/bin/env python3
"""Exercise production TOP P1/P2/P3/P5 Delta/Sigma/Omega assignments without the game or plugin build."""
import argparse
import importlib.util
import os
from pathlib import Path
import re
import subprocess
import sys
import tempfile

ROOT = Path(__file__).resolve().parents[2]
TOP = ROOT / 'BossMod/Modules/Endwalker/Ultimate/TOP'
sys.dont_write_bytecode = True
spec = importlib.util.spec_from_file_location('extract', ROOT / 'tools/dmu_regression/run.py')
extract = importlib.util.module_from_spec(spec)
spec.loader.exec_module(extract)


def read(path):
    return path.read_text(encoding='utf-8-sig')


def prepare(dest):
    # Compile the actual shared grouping algorithm, priority table and geometry.
    for name in ['WPosDir', 'Angle', 'BitMask']:
        (dest / f'{name}.cs').write_text('using System.Numerics;\n' + read(ROOT / f'BossMod/Util/{name}.cs'), encoding='utf-8')
    for name in ['CommonAssignments']:
        (dest / f'{name}.cs').write_text(read(TOP / f'{name}.cs'), encoding='utf-8')
    (dest / 'GroupAssignment.cs').write_text(read(ROOT / 'BossMod/Config/GroupAssignment.cs'), encoding='utf-8')

    source = 'namespace BossMod.Endwalker.Ultimate.TOP;\n'
    enums = read(TOP / 'TOPEnums.cs')
    source += extract.block(enums, r'^public enum SID\b[^\n]*')
    source += extract.block(enums, r'^public enum IconID\b[^\n]*')
    source += extract.block(enums, r'^public enum AID\b[^\n]*')
    source += extract.block(enums, r'^public enum OID\b[^\n]*')
    source += extract.block(enums, r'^public enum TetherID\b[^\n]*')
    config = read(TOP / 'TOPConfig.cs')
    source += '\npublic class TOPConfig {\n'
    for line in config.splitlines():
        if re.match(r'    public (?:bool|GroupAssignmentUnique) P[123]', line):
            source += line + '\n'
    source += '}\n'

    # Use the production entry points, without unrelated AOE/event infrastructure.
    for name in ['P1ProgramLoop', 'P1Pantokrator']:
        original = read(TOP / f'{name}.cs')
        source += f'\nsealed class {name}(BossModule module) : P1CommonAssignments(module) {{\n'
        source += extract.method(original, 'Assignments') + '\n'
        if name == 'P1ProgramLoop':
            source += 'public int NumTowersDone; public readonly List<Actor> _towers = [];\n'
            source += extract.method(original, 'ClassifyTower') + '\n'
            source += extract.method(original, 'GetTetherDropSpot') + '\n'
            source += 'public WPos? Drop(int group) => GetTetherDropSpot(group);\n'
        source += '}\n'

    original = read(TOP / 'P1Pantokrator.cs')
    source += '''sealed class P1FlameThrower(BossModule module) : BossComponent(module) {
        public P1Pantokrator? _pantokrator;
        public readonly List<AOEInstance> AOEs = [];
        public int NumCasts;
    ''' + extract.method(original, 'DrawArenaForeground') + '\n}\n'
    # The final guide component also keeps its actual drawing entry point.
    wave = extract.klass(original, 'P1WaveCannonKyrios')
    source += '''sealed class P1WaveCannonKyrios(BossModule module) : BossComponent(module) {
        private readonly PartyRolesConfig _roles = Service.Config.Get<PartyRolesConfig>();
    ''' + extract.method(wave, 'DrawArenaForeground') + '\n}\n'
    original = read(TOP / 'P2PartySynergy.cs')
    synergy = extract.klass(original, 'P2PartySynergy')
    source += '''sealed class P2PartySynergy(BossModule module) : CommonAssignments(module) {
        public enum Glitch { Unknown, Mid, Remote }
        public Glitch ActiveGlitch;
        private readonly TOPConfig _config = Service.Config.Get<TOPConfig>();
    '''
    for name in ['Assignments', 'OnEventIcon', 'GetNorthSouthOrder']:
        source += extract.method(synergy, name) + '\n'
    source += '}\n'
    laser = extract.klass(original, 'P2PartySynergyOpticalLaser')
    source += '''sealed class P2PartySynergyOpticalLaser(BossModule module, P2PartySynergy synergy, Actor eye) : BossComponent(module) {
        private readonly P2PartySynergy? _synergy = synergy;
        private readonly Actor? _source = eye;
        private readonly DateTime _activation = new(2026,12,1);
        public WPos Position(int slot) => Arena.Center + AssignedPosition(slot);
    ''' + extract.method(laser, 'AssignedPosition') + '\n}\n'
    stacks = extract.klass(original, 'P2PartySynergyEfficientBladework')
    source += '''sealed class P2PartySynergyEfficientBladework : BossComponent {
        private readonly P2PartySynergy? _synergy;
        private readonly TOPConfig _config = Service.Config.Get<TOPConfig>();
        private int _firstStackSlot = -1;
        private BitMask _firstGroup;
        private string _swaps = "";
        public P2PartySynergyEfficientBladework(BossModule module, P2PartySynergy synergy) : base(module) {
            _synergy = synergy;
            for (int slot=0;slot<8;++slot) if (synergy.PlayerStates[slot].Group==1) _firstGroup.Set(slot);
        }
        public bool InFirstGroup(int slot) => _firstGroup[slot];
    ''' + extract.method(stacks, 'OnEventIcon') + '\n}\n'
    source += extract.klass(read(TOP / 'P3OversampledWaveCannon.cs'), 'P3OversampledWaveCannon') + '\n'
    source += extract.klass(read(TOP / 'P5Delta.cs'), 'P5Delta') + '\n'
    for name in ['P5Sigma', 'P5SigmaTowers']:
        source += extract.klass(read(TOP / 'P5Sigma.cs'), name) + '\n'
    # Exercise the production final-position methods; shared near/far event targeting
    # and rotating-laser rendering are outside this geometry harness.
    final = extract.klass(read(TOP / 'P5Sigma.cs'), 'P5SigmaNearDistantWorld')
    source += """sealed class P5SigmaRearLasers(BossModule module) : BossComponent(module) {
        public Angle StartingDir, Rotation;
    }
    sealed class P5SigmaNearDistantWorld(BossModule module) : BossComponent(module) {
        private readonly P5SigmaRearLasers? _lasers = module.FindComponent<P5SigmaRearLasers>();
        private BitMask _dynamisStacks;
        public Actor? NearWorld, DistantWorld;
    """
    for name in ['DrawArenaForeground', 'OnStatusGain', 'SafeSpots']:
        source += extract.method(final, name) + '\n'
    source += '}\n'
    # Production Omega monitor-position and lifecycle methods; the host supplies
    # the selected near/far actors without duplicating shared debuff tracking.
    omega = extract.klass(read(TOP / 'P5Omega.cs'), 'P5OmegaOversampledWaveCannon')
    source += """sealed class P5OmegaNearDistantWorld(BossModule module) : BossComponent(module) {
        public Actor? NearWorld, DistantWorld;
    }
    sealed class P5OmegaOversampledWaveCannon(BossModule module) : BossComponent(module) {
        private readonly P5OmegaNearDistantWorld? _ndw = module.FindComponent<P5OmegaNearDistantWorld>();
        private Actor? _boss;
        private Angle _bossAngle;
        private readonly List<WPos> Spreads = [];
    """
    for name in ['DrawArenaForeground', 'OnCastStarted', 'OnEventCast', 'SafeSpots']:
        source += extract.method(omega, name) + '\n'
    source += '}\n'
    (dest / 'Production.cs').write_text(source, encoding='utf-8')
    for name in ['Program.cs', 'Delta.cs', 'Sigma.cs', 'Omega.cs', 'Stubs.cs']:
        (dest / name).write_text(read(Path(__file__).with_name(name)), encoding='utf-8')
    (dest / 'Regression.csproj').write_text('''<Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <OutputType>Exe</OutputType><TargetFramework>net11.0</TargetFramework>
        <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
        <LangVersion>preview</LangVersion><UseSharedCompilation>false</UseSharedCompilation>
        <NoWarn>CS0649</NoWarn>
      </PropertyGroup>
    </Project>''', encoding='utf-8')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--dotnet', default='dotnet')
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix='top-regression-') as directory:
        dest = Path(directory)
        prepare(dest)
        subprocess.run([args.dotnet, 'run', '--project', str(dest / 'Regression.csproj')],
                       check=True, env={**os.environ, 'DOTNET_CLI_USE_MSBUILD_SERVER': '0'})


if __name__ == '__main__':
    main()
