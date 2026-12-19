using System;
using System.Collections.Generic;
using System.Globalization;

namespace ReviewDesk
{
    public sealed class TurnRecord
    {
        public int WaitingBlocks {get;set;}
        public string Sent {get;set;}
        public string Stopped {get;set;}
        public string Back {get;set;}
        public string CardName {get;set;}
        public int Think { get; set; }
        public int Wait { get; set; }
        public int Blocks { get; set; }
        public bool Auto { get; set; }
        public bool Submitted { get; set; }
        public bool Acknowledged { get; set; }

        // Offsets from submission, in active seconds. An actual Stop can precede
        // or follow the 60-second nudge. Null means we never saw that event.
        public int? ReplyAt { get; set; }
        public int? AlertAt { get; set; }
    }

    public sealed class LessonRecord
    {
        public string Id {get;set;}
        public string Topic {get;set;}
        public string Step {get;set;}
        public string Mode {get;set;}
        public string Exam {get;set;}
        public bool Archived {get;set;}
        public string End {get;set;}
        public bool Short {get;set;}
        public List<Trace> Events {get;set;}
        public string Start { get; set; }
        public string Subject { get; set; }
        public int Target { get; set; }
        public bool Passed { get; set; }
        public List<TurnRecord> Turns { get; set; }
        public int Blocks { get; set; }

        public LessonRecord() { Turns = new List<TurnRecord>(); }
    }

    // Single-threaded. The UI calls Tick with elapsed, whole active seconds.
    // The history points at Record, so crash snapshots include the live turn.
    internal sealed class LessonEngine
    {
        internal const int AlertSeconds = 60;
        internal readonly LessonRecord Record;
        internal bool Waiting { get; private set; }
        internal bool Alert { get; private set; }
        internal bool Arrived { get; private set; }
        internal bool Paused { get; private set; }
        internal int Seconds { get; private set; }
        internal bool Finished { get; private set; }
        internal int CurrentThink { get { return current.Think; } }
        internal int CurrentWait { get { return current.Wait; } }
        internal int RoundNumber
        {
            get { return Record.Turns.Count + (attached || Finished ? 0 : 1); }
        }
        internal bool CanPass
        {
            get { return !Finished && !Paused && (Seconds >= Record.Target || (Record.Exam=="通过" && Record.Archived && Record.Mode=="成果")); }
        }

        private TurnRecord current = new TurnRecord();
        private bool attached;

        internal TurnRecord Current {get{return current;}}
        internal LessonEngine(LessonRecord r){
            Record=r;
            foreach(var t in r.Turns) Seconds+=t.Think+t.Wait;
            if(r.Turns.Count>0){
                var t=r.Turns[r.Turns.Count-1];
                if(!t.Acknowledged){current=t;attached=true;Waiting=t.Submitted;Arrived=Waiting&&t.ReplyAt.HasValue;Alert=Arrived||t.AlertAt.HasValue;}
            }
            Paused=true;
        }
        internal void CancelWait(){
            if(!Waiting||Arrived)return;
            current.Think+=current.Wait;current.Wait=0;current.Sent=null;current.Submitted=current.Auto=false;
            current.WaitingBlocks=0;current.AlertAt=null;Waiting=Alert=false;
        }
        internal LessonEngine(string subject, int minutes)
        {
            if (minutes < 1 || minutes > Int32.MaxValue / 60)
                throw new ArgumentOutOfRangeException("minutes");
            Record = new LessonRecord
            {
                Start = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                Subject = (subject ?? "").Trim(),
                Target = minutes * 60
            };
        }

        private void Attach()
        {
            if (attached) return;
            Record.Turns.Add(current);
            attached = true;
        }

        internal bool Submit(bool auto)
        {
            if (Paused || Finished || Waiting) return false;
            Attach();
            current.Submitted = true;
            current.Auto = auto;
            Waiting = true;
            return true;
        }

        internal void Reply()
        {
            // A completion delivered while paused must not consume active time.
            // Present the already-arrived result on resume.
            if (!Waiting || Finished || Arrived) return;
            Arrived = true;
            current.ReplyAt = CurrentWait;
            if (!Paused) RaiseAlert(CurrentWait);
        }

        private void RaiseAlert(int at)
        {
            if (Alert) return;
            Alert = true;
            current.AlertAt = at;
        }

        internal void Acknowledge()
        {
            if (!Waiting || Paused || Finished) return;
            current.Acknowledged = true;
            Waiting = Alert = Arrived = false;
            current = new TurnRecord();
            attached = false;
        }

        internal void Block()
        {
            if (Finished || Paused || Record.Blocks == Int32.MaxValue) return;
            Attach();
            Record.Blocks++;
            current.Blocks++; if(Waiting)current.WaitingBlocks++;
        }

        internal void Tick(int seconds)
        {
            if (seconds <= 0 || Finished || Paused || Seconds == Int32.MaxValue) return;
            seconds = Math.Min(seconds, Int32.MaxValue - Seconds);
            Attach();
            Seconds += seconds;
            if (!Waiting)
            {
                current.Think += seconds;
                return;
            }
            current.Wait += seconds;
            // The threshold might be crossed between poll ticks. Never infer a reply.
            if (CurrentWait >= AlertSeconds) RaiseAlert(AlertSeconds);
        }

        internal void Pause()
        {
            if (Paused || Finished) return;
            Paused = true;
        }

        internal void Resume()
        {
            if (!Paused || Finished) return;
            Paused = false;
            if (Waiting && Arrived) RaiseAlert(CurrentWait);
        }

        internal bool Finish(bool pass)
        {
            if (Finished || (pass && !CanPass)) return false;
            Record.Passed = pass;
            Waiting = Alert = Arrived = Paused = false;
            Finished = true;
            return true;
        }
    }
}
