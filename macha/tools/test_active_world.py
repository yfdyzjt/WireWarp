# SPDX-License-Identifier: GPL-3.0-only
import json
from pathlib import Path
import subprocess
import tempfile
import unittest
from unittest.mock import Mock
from active_world import active_tickets, select_ticket, still_waiting
from quickstart import launch_active

class ActiveWorldTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.prefix = self.root/'世界 & test (1)'
        for ext in ('.wwir','.wwio'):
            Path(str(self.prefix)+ext).touch()
        self.ticket = dict(version=1,pid=123,started='100',world=str(self.prefix),generation='a'*32,state='waiting')
        self.exe = self.root/'zig-out/bin/macha.exe'
        self.exe.parent.mkdir(parents=True)
        self.exe.touch()
    def write(self, **changes):
        t=dict(self.ticket,**changes)
        (self.root/f'WireWarp-active-v042-{t["pid"]}.json').write_text(json.dumps(t),encoding='utf-8')
        return t
    def discover(self):
        return active_tickets(self.root,started=lambda pid: '100' if pid in (123,124) else None)
    def test_live_ticket_and_explicit(self):
        self.write()
        self.assertEqual(self.discover(),[self.ticket])
        self.assertEqual(select_ticket(self.discover(),str(self.prefix)+'.wwir'),self.ticket)
        with self.assertRaises(ValueError): select_ticket(self.discover(),str(self.root/'other'))
    def test_stale_and_malformed(self):
        for changes in ({'started':'99'},{'generation':'bad'},{'world':'relative'},{'state':'unknown'},{'version':2}):
            self.write(**changes); self.assertEqual(self.discover(),[])
        (self.root/'WireWarp-active-v042-123.json').write_text('{broken')
        self.assertEqual(self.discover(),[])
        self.write(pid=125); self.assertEqual(self.discover(),[])
    def test_multiple_and_absent(self):
        self.assertIsNone(select_ticket([]))
        self.write(); self.write(pid=124)
        with self.assertRaises(ValueError): select_ticket(self.discover())
    def test_preparing_and_connected(self):
        run=Mock()
        for state,rc in [('preparing',1),('connected',0)]:
            self.assertEqual(launch_active(self.root,self.write(state=state),{},run=run,discover=self.discover),rc)
        run.assert_not_called()
    def test_build_and_launch(self):
        self.write(); run=Mock(side_effect=[subprocess.CompletedProcess([],0),subprocess.CompletedProcess([],7)])
        self.assertEqual(launch_active(self.root,self.ticket,{},run=run,discover=self.discover,find_zig=lambda _: 'zig'),7)
        self.assertEqual(run.call_args_list[0].kwargs['env']['WWORLD'],str(self.prefix))
        self.assertEqual(run.call_args_list[1].args[0],[str(self.exe),'serve'])
    def test_generation_changed_during_build(self):
        self.write()
        def build(*args,**kwargs):
            self.write(generation='b'*32)
            return subprocess.CompletedProcess([],0)
        run=Mock(side_effect=build)
        self.assertEqual(launch_active(self.root,self.ticket,{},run=run,discover=self.discover,find_zig=lambda _: 'zig'),1)
        self.assertEqual(run.call_count,1)
    def test_reuse_never_builds(self):
        self.write(); run=Mock(return_value=subprocess.CompletedProcess([],9))
        self.assertEqual(launch_active(self.root,self.ticket,{},reuse=True,run=run,discover=self.discover,find_zig=lambda _: None),9)
        self.assertEqual(run.call_count,1)
        self.assertEqual(run.call_args.args[0],[str(self.exe),'serve'])
    def test_missing_pair_and_executable(self):
        self.write(); run=Mock()
        self.exe.unlink()
        with self.assertRaises(ValueError): launch_active(self.root,self.ticket,{},reuse=True,run=run,discover=self.discover)
        Path(str(self.prefix)+'.wwir').unlink()
        with self.assertRaises(ValueError): launch_active(self.root,self.ticket,{},run=run,discover=self.discover)
        run.assert_not_called()
    def test_ticket_changed_before_launch(self):
        self.write(generation='b'*32); run=Mock()
        self.assertFalse(still_waiting(self.ticket,self.discover))
        with self.assertRaises(ValueError): launch_active(self.root,self.ticket,{},reuse=True,run=run,discover=self.discover)
        run.assert_not_called()
    def test_build_failure_and_missing_zig(self):
        self.write(); run=Mock(return_value=subprocess.CompletedProcess([],4))
        self.assertEqual(launch_active(self.root,self.ticket,{},run=run,discover=self.discover,find_zig=lambda _: 'zig'),4)
        self.assertEqual(run.call_count,1)
        with self.assertRaises(ValueError): launch_active(self.root,self.ticket,{},run=run,discover=self.discover,find_zig=lambda _: None)
        self.assertEqual(run.call_count,1)

if __name__ == '__main__': unittest.main(verbosity=2)
