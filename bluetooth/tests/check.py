from pathlib import Path
import configparser, subprocess, tempfile, os
base=Path(__file__).resolve().parents[2]
def read(f): return (base/f).read_text()
cs=read('bluetooth/receiver/Receiver.cs')
adapter=read('src/bt_source.inc').replace('\\\\','\\')
for resource in [r'Local\GTAVI.Bluetooth.Gate.1',r'Local\GTAVI.Bluetooth.PCM.1']:
    assert resource in cs and resource in adapter
for token in ['192032','0x31525442','48000','view.Write(24,1)','view.Write(24,0)','view.Write(8,written)','view.Write(16,GetTickCount64())']:
    assert token in cs,token
assert cs.index('path.EndsWith(phoneId') < cs.index('output.Mute(true')
assert 'output.Mute(original' in cs and 'Matched==1' in cs
remote=read('bluetooth/receiver/Remote.ps1')
for cmd in ['Next','Previous','Play','Pause']:
    assert cmd in remote and 'GTAVI.Bluetooth.'+cmd+'.1' in read('src/radio_engine.cpp')
assert 'bluetooth:pcm' in read('src/plugin.cpp')
station=configparser.ConfigParser()
station.read(base/'package/plugins/gta6-custom-radio/stations/Bluetooth/station.ini')
assert station['station']['source']=='bluetooth' and station['station']['world_genre']=='none'
assert 'separate_stations=1' in read('package/plugins/gta6-custom-radio/radio.ini').splitlines()
for name in ('ring','source','runner'):
    with tempfile.TemporaryDirectory() as tmp:
        out=Path(tmp)/'test'
        subprocess.run(['g++','-Wall','-Wextra','-Werror','-std=c++20','-O2','-fsanitize=undefined,address',str(base/('bluetooth/tests/'+name+'_test.cpp')),'-o',str(out)],check=True)
        subprocess.run([str(out)],check=True,env=dict(os.environ,ASAN_OPTIONS='detect_leaks=0'))
print('PASS: transport and station contracts')
ps=read('bluetooth/receiver/Start.ps1')
assert read('bluetooth/VERSION').strip() in ps
assert '-Mode Compare' in read('bluetooth/Compare-Audio.cmd')
assert 'out ulong position' in cs and 'PacketStats.Test();' in cs
assert 'Compare-Audio.cmd' in read('.github/workflows/build.yml')
assert 'position>expected' in cs and 'condition && gap' in cs
print('PASS: compare launcher, report version and packaging')
with tempfile.TemporaryDirectory() as tmp:
    out=Path(tmp)/'test'
    subprocess.run(['g++','-Wall','-Wextra','-Werror','-std=c++20','-O2',str(base/'tests/telegram/clock_test.cpp'),'-o',str(out)],check=True)
    subprocess.run([str(out)],check=True)
