import csv,json,tempfile,unittest
from pathlib import Path
from summarize import summarize

class Tests(unittest.TestCase):
    def run_case(self,records,tail='',mode='native'):
        with tempfile.TemporaryDirectory() as tmp:
            p=Path(tmp);(p/'session.json').write_text(json.dumps(dict(schema=1,engine='terraria-native',campfire=mode)))
            (p/'events.jsonl').write_text(''.join(json.dumps(r)+'\n' for r in records)+tail)
            return summarize(p)
    def start(self,i,x=10):return dict(kind='started',event_id=i,x=x,y=20)
    def end(self,i,ms=100,x=10,kind='completed'):return dict(kind=kind,event_id=i,x=x,y=20,native_wall_ms=ms)
    def test_completed(self):
        r=self.run_case([self.start(1),self.end(1,180000),self.start(2),self.end(2,160000)])
        self.assertEqual(r['by_coordinate'][0]['median_native_wall_ms'],170000)
    def test_incomplete(self):
        r=self.run_case([self.start(1)],'{');self.assertEqual(r['completed'],0);self.assertEqual(r['incomplete'],1)
    def test_failure(self):
        r=self.run_case([self.start(1),self.end(1,2,kind='failed')]);self.assertEqual(r['failed'],1);self.assertEqual(r['by_coordinate'],[])
    def test_coordinate_groups(self):
        r=self.run_case([self.start(1),self.end(1),self.start(2,11),self.end(2,x=11)]);self.assertEqual(len(r['by_coordinate']),2)
    def test_orphan(self):
        with self.assertRaises(ValueError):self.run_case([self.end(1)])
    def test_duplicate(self):
        with self.assertRaises(ValueError):self.run_case([self.start(1),self.end(1),self.end(1)])
    def test_mismatch(self):
        with self.assertRaises(ValueError):self.run_case([self.start(1),self.end(1,x=11)])
    def test_no_event(self):self.assertEqual(self.run_case([])['started'],0)
    def test_legacy(self):
        mode='legacy-1.4.4.9'; s=self.start(1); t=self.end(1)
        s['campfire']=mode; t.update(campfire=mode,campfire_calls=4,legacy_campfire_applied=4,campfire_bounds_rejected=0)
        r=self.run_case([s,t],mode=mode); self.assertEqual(r['campfire'],mode);self.assertEqual(r['completed'],1)
    def test_mode_mismatch(self):
        t=self.end(1); t['campfire']='legacy-1.4.4.9'
        with self.assertRaises(ValueError):self.run_case([self.start(1),t])
if __name__=='__main__' :unittest.main(verbosity=2)
