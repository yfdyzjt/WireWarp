# SPDX-License-Identifier: GPL-3.0-only
import json, os, subprocess, tempfile, unittest
from pathlib import Path
from unittest.mock import Mock, patch
from junction_setup import active_tickets, select_ticket, prepare, still_waiting
from quickstart import build_and_launch, launch_active, main
from test_mixed_composition import static_fixture, recorded
from aot_generate import parse, topology
from compose_mixed_graph import Part,read_program

class SetupTests(unittest.TestCase):
    def setUp(self):
        self.tmp=tempfile.TemporaryDirectory();self.addCleanup(self.tmp.cleanup)
        self.root=Path(self.tmp.name);self.work=self.root/('WireWarp-mixed-123-'+'a'*32);self.work.mkdir()
        self.ticket=dict(version=1,pid=123,started='999',state='waiting',world=str(self.root/'World 雪'),work=str(self.work),reason='supported')
        self.path=self.root/'WireWarp-junction-v43-123.json'
        self.path.write_text(json.dumps(self.ticket),encoding='utf8')
    def discover(self):return active_tickets(self.root,lambda _: '999')
    def parts(self):
        for name,raw in zip(('static.wwir','static.wwio','dynamic.wwir','dynamic.wwio','dynamic.wwdp'),(*static_fixture(32),*recorded())):(self.work/name).write_bytes(raw)
    def test_ticket(self):
        self.assertEqual(self.discover(),[self.ticket]);self.assertEqual(active_tickets(self.root,lambda _: '998'),[])
        self.assertEqual(select_ticket(self.discover(),self.ticket['world']+'.wld'),self.ticket)
        with self.assertRaises(ValueError):select_ticket(self.discover(),str(self.root/'other'))
        with self.assertRaises(ValueError):select_ticket([self.ticket,self.ticket])
    def test_invalid_folder(self):
        t=dict(self.ticket,work=str(self.root));self.path.write_text(json.dumps(t));self.assertEqual(self.discover(),[])
    def test_native_ticket(self):
        t=dict(self.ticket,state='native',work=None);self.path.write_text(json.dumps(t));self.assertEqual(self.discover(),[t]);self.assertFalse(still_waiting(t,self.discover))
        with self.assertRaises(ValueError):prepare(t,self.discover)
    def test_compose_and_same_runner(self):
        self.parts();p=prepare(self.ticket,self.discover)
        g,i,d=[Path(str(p)+e).read_bytes() for e in ('.wwir','.wwio','.wwdp')];topology(parse(g));read_program(d,Part.read(g,i))
        exe=self.root/'zig-out/bin/macha.exe';exe.parent.mkdir(parents=True);exe.touch()
        run=Mock(return_value=subprocess.CompletedProcess([],0))
        self.assertEqual(build_and_launch(self.root,p,{},run,ready=lambda:still_waiting(self.ticket,self.discover)),0)
        self.assertEqual(run.call_args_list[0].args[0][-1],'BuildV42.cmd v4.1 /nopause')
        self.assertEqual(run.call_args_list[1].args[0],[str(exe),'serve'])
        self.assertEqual(run.call_args_list[0].kwargs['env']['WWORLD'],str(p))
    def test_stale_no_launch(self):
        self.parts();p=prepare(self.ticket,self.discover);self.path.unlink()
        with self.assertRaises(ValueError):prepare(self.ticket,self.discover)
        exe=self.root/'zig-out/bin/macha.exe';exe.parent.mkdir(parents=True);exe.touch()
        run=Mock(return_value=subprocess.CompletedProcess([],0))
        self.assertEqual(build_and_launch(self.root,p,{},run,ready=lambda:False),1);self.assertEqual(run.call_count,1)
    def test_bad_part_no_publish(self):
        self.parts();(self.work/'dynamic.wwdp').write_bytes(b'invalid')
        with self.assertRaises(ValueError):prepare(self.ticket,self.discover)
        self.assertFalse((self.work/'combined.wwir').exists())
    def test_same_runner_for_fixed(self):
        exe=self.root/'zig-out/bin/macha.exe';exe.parent.mkdir(parents=True);exe.touch()
        run=Mock(return_value=subprocess.CompletedProcess([],0));self.assertEqual(build_and_launch(self.root,self.root/'ordinary',{},run),0)
        self.assertEqual(run.call_args_list[1].args[0],[str(exe),'serve'])

    def ordinary(self, state='waiting', files=True):
        t=dict(self.ticket,kind='ordinary',generation='b'*32,state=state,work=None,world=str(self.root/'World 雪 & (1).wld'))
        self.path.write_text(json.dumps(t),encoding='utf8')
        if files:
            for ext in ('.wwir','.wwio'):Path(t['world']+ext).touch()
        return t
    def runner(self):
        exe=self.root/'zig-out/bin/macha.exe';exe.parent.mkdir(parents=True,exist_ok=True);exe.touch()
        return exe,Mock(return_value=subprocess.CompletedProcess([],0))
    def test_ordinary_active_selection(self):
        t=self.ordinary();exe,run=self.runner()
        for ext in ('.wwir','.wwio'):(self.root/('stale'+ext)).touch()
        self.assertEqual(self.discover(),[t]);self.assertEqual(select_ticket(self.discover(),t['world']),t)
        self.assertEqual(select_ticket(self.discover(),t['world']+'.wld'),t)
        self.assertEqual(prepare(t,self.discover),Path(t['world']))
        self.assertEqual(launch_active(self.root,t,{},run=run,discover=self.discover,find_zig=lambda _:'zig'),0)
        self.assertEqual(run.call_count,2)
        self.assertEqual(run.call_args_list[0].kwargs['env']['WWORLD'],t['world'])
        self.assertEqual(run.call_args_list[1].args[0],[str(exe),'serve'])
        self.assertFalse((self.work/'combined.wwir').exists())
    def test_ordinary_reuse(self):
        t=self.ordinary();exe,run=self.runner()
        self.assertEqual(launch_active(self.root,t,{},reuse=True,run=run,discover=self.discover,find_zig=lambda _:None),0)
        self.assertEqual(run.call_count,1);self.assertEqual(run.call_args.args[0],[str(exe),'serve'])
    def test_ordinary_nonwaiting_never_launches(self):
        for state,result in [('preparing',1),('connected',0),('native',1)]:
            t=self.ordinary(state,False);run=Mock()
            self.assertEqual(launch_active(self.root,t,{},run=run,discover=self.discover),result);run.assert_not_called()
    def test_ordinary_missing_exports(self):
        t=self.ordinary(files=False);run=Mock()
        with self.assertRaisesRegex(ValueError,'export pair missing'):launch_active(self.root,t,{},run=run,discover=self.discover)
        run.assert_not_called()
    def test_ordinary_reopened_during_build(self):
        t=self.ordinary();exe,run=self.runner()
        def reopened(*args,**kwargs):
            self.path.write_text(json.dumps(dict(t,generation='c'*32)),encoding='utf8')
            return subprocess.CompletedProcess([],0)
        run.side_effect=reopened
        self.assertEqual(launch_active(self.root,t,{},run=run,discover=self.discover,find_zig=lambda _:'zig'),1)
        self.assertEqual(run.call_count,1)
    def test_ordinary_second_instance_during_build(self):
        t=self.ordinary();exe,run=self.runner()
        def second(*args,**kwargs):
            (self.root/'WireWarp-junction-v43-456.json').write_text(json.dumps(dict(t,pid=456)),encoding='utf8')
            return subprocess.CompletedProcess([],0)
        run.side_effect=second
        self.assertEqual(launch_active(self.root,t,{},run=run,discover=self.discover,find_zig=lambda _:'zig'),1)
        self.assertEqual(run.call_count,1)
        with self.assertRaises(ValueError):select_ticket(self.discover())
    def test_ordinary_bad_ticket(self):
        t=self.ordinary()
        for updates in [dict(generation='bad'),dict(kind='unknown'),dict(work=str(self.work))]:
            self.path.write_text(json.dumps(dict(t,**updates)),encoding='utf8');self.assertEqual(self.discover(),[])
    def test_cli_automatic_and_manual_fallback(self):
        t=self.ordinary()
        with patch('sys.argv',['quickstart.py','--unattended']),patch.dict(os.environ,{},clear=True),patch('junction_setup.active_tickets',return_value=[t]),patch('quickstart.launch_active',return_value=0) as launch,patch('quickstart.select_world') as manual:
            self.assertEqual(main(),0);launch.assert_called_once();manual.assert_not_called()
        with patch('sys.argv',['quickstart.py']),patch.dict(os.environ,{},clear=True),patch('junction_setup.active_tickets',return_value=[]),patch('quickstart.select_world',return_value=None) as manual:
            self.assertEqual(main(),0);manual.assert_called_once()
    def test_new_module_ticket_same_runner(self):
        t=dict(self.ticket,kind='junction',generation='d'*32);self.path.write_text(json.dumps(t),encoding='utf8');self.parts();exe,run=self.runner()
        self.assertEqual(launch_active(self.root,t,{},run=run,discover=self.discover,find_zig=lambda _:'zig'),0)
        self.assertEqual(run.call_count,2);self.assertEqual(run.call_args_list[1].args[0],[str(exe),'serve'])

if __name__=='__main__':unittest.main(verbosity=2)
