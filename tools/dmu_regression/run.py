#!/usr/bin/env python3
"""Compile actual DMU solver/component bodies in a small, game-independent event host.

Requires Python 3.10+ and the .NET 10 SDK. No third-party Python/NuGet packages.
This tests logic and event ordering, not Dalamud rendering or replay integration.
"""
import argparse
import os
from pathlib import Path
import re
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[2]
DMU = ROOT / 'BossMod/Modules/Dawntrail/Ultimate/DMU'


def block(source, pattern):
    match = re.search(pattern, source, re.MULTILINE)
    if not match:
        raise ValueError(f'Missing production declaration: {pattern}')
    if match.group().rstrip().endswith(';'):
        return match.group()
    start = source.index('{', match.end())
    depth = 0
    for end in range(start, len(source)):
        depth += (source[end] == '{') - (source[end] == '}')
        if depth == 0:
            return source[match.start():end + 1]
    raise ValueError(f'Unclosed production declaration: {pattern}')


def klass(source, name):
    return block(source, rf'^(?:sealed |static )?(?:partial )?class {name}\b[^\n]*')


def method(source, name):
    return block(source, rf'^    (?:public|private|internal|protected)[^\n]*\b{name}\([^\n]*\)\s*$')


def prepare(destination):
    source = ('using System; using System.Collections.Generic; using System.Linq; '
              'using System.Numerics; using System.Runtime.InteropServices;\n'
              'namespace BossMod.Dawntrail.Ultimate.DMU;\n')
    selections = {
        'Phase2.cs': ['Trine', 'DMUHelpers'],
        'KoreanPhase2.cs': ['ForsakenKoreanAssignments', 'Trine'],
        'KoreanPhase3.cs': ['KoreanP3Positions', 'KoreanP3BlackHoleAssignments'],
        'Phase5.cs': ['Celestriad', 'P5ForsakenBait'],
        'KoreanPhase5.cs': ['KoreanP5Positions', 'Celestriad', 'P5ForsakenBait'],
        'DMUNaur.cs': ['DMUNaur'],
    }
    for filename, names in selections.items():
        original = (DMU / filename).read_text(encoding='utf-8-sig')
        source += '\n'.join(klass(original, name) for name in names) + '\n'
        if filename == 'Phase2.cs':
            shapes = klass(original, 'ForsakenShapes')
            helpers = klass((DMU / 'KoreanPhase2.cs').read_text(encoding='utf-8-sig'), 'ForsakenShapes')
            # The inline enum already contains its entire body.
            shape_enum = re.search(r'public enum Shape[^\n]*\}', shapes).group()
            source += ('static class ForsakenShapes {\n' + shape_enum + '\n'
                       + method(helpers, 'KoreanTowerPosition') + '\n'
                       + method(helpers, 'KoreanHelperPosition') + '\n}\n')
    enums = (DMU / 'DMUEnums.cs').read_text(encoding='utf-8-sig')
    for name in ['AID', 'OID', 'SID', 'Animations']:
        source += block(enums, rf'^public enum {name}\b[^\n]*') + '\n'
    config = (DMU / 'DMUConfig.cs').read_text(encoding='utf-8-sig')
    # Exercise the complete strategy resolution and old save names, not just the enum.
    source += '\n'.join(line for line in config.splitlines()
                        if not line.lstrip().startswith(('[', 'namespace '))) + '\n'
    (destination / 'Production.cs').write_text(source, encoding='utf-8')
    for name in ['WPosDir', 'Angle', 'BitMask']:
        original = (ROOT / f'BossMod/Util/{name}.cs').read_text(encoding='utf-8-sig')
        (destination / f'{name}.cs').write_text(
            'using System.Numerics;\n' + original, encoding='utf-8')
    for name in ['Program.cs', 'Stubs.cs']:
        (destination / name).write_text(Path(__file__).with_name(name).read_text(encoding='utf-8'), encoding='utf-8')
    (destination / 'Regression.csproj').write_text('''<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType><TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings><Nullable>enable</Nullable>
    <LangVersion>preview</LangVersion><UseSharedCompilation>false</UseSharedCompilation>
    <NoWarn>CS9113;CS0649</NoWarn>
  </PropertyGroup>
</Project>''', encoding='utf-8')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--dotnet', default='dotnet', help='Path to dotnet executable')
    args = parser.parse_args()
    with tempfile.TemporaryDirectory(prefix='dmu-regression-') as directory:
        path = Path(directory)
        prepare(path)
        subprocess.run([args.dotnet, 'run', '--project', str(path / 'Regression.csproj'),
                        '-p:UseSharedCompilation=false'], check=True,
                       env={**os.environ, 'DOTNET_CLI_USE_MSBUILD_SERVER': '0'})


if __name__ == '__main__':
    main()
