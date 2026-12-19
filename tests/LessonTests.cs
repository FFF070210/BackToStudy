using System;
using System.Globalization;
using System.Linq;
using System.Web.Script.Serialization;
using ReviewDesk;

internal static class LessonTests
{
    static int passed, failed;
    static LessonEngine NewEngine() { return new LessonEngine("数据结构", 60); }
    static void Test(string title, Action action)
    {
        try { action(); passed++; Console.WriteLine("PASS " + title); }
        catch (Exception ex) { failed++; Console.WriteLine("FAIL " + title + " - " + ex.Message); }
    }
    static void Check(bool ok, string label)
    {
        if (!ok) throw new InvalidOperationException(label);
    }
    static void Counts(LessonEngine e)
    {
        Check(e.Seconds == e.Record.Turns.Sum(r => (long)r.Think + r.Wait), "total seconds");
        Check(e.Record.Blocks == e.Record.Turns.Sum(r => r.Blocks), "total blocks");
        Check(e.Record.Turns.All(r => r.Think >= 0 && r.Wait >= 0 && (!r.Acknowledged || r.Submitted)), "turn fields");
        Check(e.Record.Turns.All(r => !r.AlertAt.HasValue || r.AlertAt.Value <= Math.Min(60,r.Wait)), "alert offset");
        Check(e.Record.Turns.All(r => !r.ReplyAt.HasValue || r.ReplyAt.Value <= r.Wait), "reply offset");
    }
    static int Main()
    {
        Test("initial thinking and local date format",delegate {
            var e=NewEngine();
            DateTime stamp;
            Check(DateTime.TryParseExact(e.Record.Start,"yyyy-MM-dd HH:mm:ss",CultureInfo.InvariantCulture,DateTimeStyles.None,out stamp),"date");
            Check(e.Record.Subject=="数据结构" && e.Record.Target==3600 && e.RoundNumber==1 && e.Record.Turns.Count==0,"target");
            e.Tick(-4);e.Tick(0);e.Tick(245);e.Block();
            Check(e.CurrentThink==245 && e.CurrentWait==0 && e.Seconds==245 && e.RoundNumber==1,"initial seconds");
            Check(e.Record.Turns.Single().Blocks==1 && !e.Record.Turns.Single().Submitted,"unsubmitted entry");
            Counts(e);
        });
        Test("manual submission and duplicate hook",delegate {
            var e=NewEngine();e.Tick(21);
            Check(e.Submit(false),"manual");
            e.Tick(5);Check(!e.Submit(true) && !e.Submit(false),"duplicates");
            e.Tick(54);
            Check(!e.Alert && !e.Arrived && e.Waiting && e.CurrentWait==59 && e.CurrentThink==21,"pre-alert");
            Check(!e.Record.Turns.Single().Auto,"wrong source");
            e.Acknowledge();e.Acknowledge();e.Reply();
            Check(!e.Waiting && !e.Arrived && !e.Alert && e.RoundNumber==2 && e.CurrentWait==0,"manual ack");
            Check(e.Record.Turns.Single().Acknowledged && !e.Record.Turns[0].ReplyAt.HasValue,"manual did not imply a signal");
            Counts(e);
        });
        Test("quick automatic reply and delayed return", delegate {
            var e=NewEngine();e.Submit(true);e.Tick(7);e.Reply();
            Check(e.Alert && e.Arrived && e.Waiting,"completion");
            e.Tick(75);e.Reply();e.Acknowledge();
            var r=e.Record.Turns.Single();
            Check(r.Auto && r.Submitted && r.ReplyAt==7 && r.AlertAt==7 && r.Wait==82 && r.Acknowledged,"signal offsets");
            Check(e.RoundNumber==2 && e.Seconds==82,"new round");
            Counts(e);
        });
        Test("timeout does not invent reply, then late completion", delegate {
            var e=NewEngine();e.Submit(true);e.Tick(59);e.Tick(1);e.Block();
            Check(e.Waiting && e.Alert && !e.Arrived && e.CurrentWait==60,"timeout");
            e.Tick(21);e.Reply();e.Tick(12);e.Block();e.Acknowledge();
            var r=e.Record.Turns.Single();
            Check(r.AlertAt==60 && r.ReplyAt==81 && r.Wait==93 && r.Blocks==2,"late reply");
            Counts(e);
        });
        Test("tick crosses boundary, no reply, unfinished wait exits",delegate {
            var e=NewEngine();e.Submit(true);e.Tick(98);Check(e.Finish(false),"abort");
            var r=e.Record.Turns.Single();
            Check(r.AlertAt==60 && !r.ReplyAt.HasValue && !r.Acknowledged && r.Wait==98 && !e.Record.Passed,"unfinished wait");
            Counts(e);
        });
        Test("pause freezes counters, resume after completion during pause",delegate {
            var e=NewEngine();e.Tick(201);e.Submit(true);e.Tick(38);
            e.Pause();e.Pause();e.Tick(1000);e.Reply();e.Block();e.Acknowledge();
            Check(e.Paused && e.Waiting && !e.Alert && e.Arrived && e.CurrentWait==38 && e.Record.Blocks==0,"paused");
            e.Resume();e.Tick(4);e.Resume();
            Check(e.Waiting && e.Alert && e.Arrived && e.CurrentWait==42 && e.Seconds==243,"resume");
            var r=e.Record.Turns.Single();Check(r.ReplyAt==38 && r.AlertAt==38,"paused offset");Counts(e);
        });
        Test("do not unlock at the target automatically",delegate {
            var e=new LessonEngine("大学物理", 50);
            e.Tick(2999);Check(!e.CanPass && !e.Finish(true) && !e.Finished,"early pass");
            e.Tick(1);Check(e.CanPass && !e.Record.Passed && !e.Finished,"wait for user");
            e.Pause();Check(!e.CanPass && !e.Finish(true),"paused passage");e.Resume();
            e.Tick(15);e.Block();Check(e.CanPass && e.Finish(true) && e.Record.Passed,"explicit pass");
            Check(e.Finished && !e.CanPass && e.Record.Turns.Single().Think==3015,"finish");
            e.Tick(999);e.Pause();e.Resume();e.Acknowledge();e.Block();e.Reply();
            Check(!e.Submit(true) && !e.Finish(false) && !e.Finish(true) && e.Seconds==3015 && e.Record.Blocks==1,"immutable");
            Counts(e);
        });
        Test("no phantom turn after acknowledging last response",delegate {
            var e=new LessonEngine("理论力学", 90);
            int[] delays={80,60,35,40,10};
            foreach(int seconds in delays)
            {
                e.Tick(1035);e.Submit(true);e.Tick(seconds);e.Reply();e.Acknowledge();
            }
            Check(e.Record.Turns.Count==5 && e.Seconds==5400 && e.CanPass && e.Finish(true),"five turns");
            Check(e.RoundNumber==5 && e.Record.Turns.All(r=>r.Submitted && r.Acknowledged),"last turn");
            Counts(e);
        });
        Test("empty module and late abort give no reward",delegate {
            var e=NewEngine();e.Pause();Check(e.Finish(false) && !e.Record.Passed && e.Record.Turns.Count==0,"empty");
            e=NewEngine();e.Tick(4500);Check(e.Finish(false) && !e.Record.Passed && e.Record.Turns.Count==1,"abort after target");
            Counts(e);
        });
        Test("serialize both missing and zero-second replies",delegate {
            var e=NewEngine();e.Submit(true);e.Reply();e.Acknowledge();
            e.Tick(450);e.Block();e.Submit(false);e.Tick(65);e.Acknowledge();
            var json=new JavaScriptSerializer();
            var r=json.Deserialize<LessonRecord>(json.Serialize(e.Record));
            Check(r.Turns.Count==2 && r.Turns[0].ReplyAt==0 && r.Turns[0].AlertAt==0 && !r.Turns[1].ReplyAt.HasValue && r.Turns[1].AlertAt==60,"offset serialization");
            Check(r.Blocks==1 && r.Start==e.Record.Start && !r.Passed,"module serialization");
            Counts(e);
        });
        Test("very long tick and overflow protection",delegate {
            var e=NewEngine();e.Tick(11);e.Submit(true);e.Tick(Int32.MaxValue);e.Tick(5);
            Check(e.Seconds==Int32.MaxValue && e.CurrentWait==Int32.MaxValue-11 && e.Alert && !e.Arrived,"saturation");Counts(e);
        });
        Test("random sequences preserve time, flags, and episode counts",delegate {
            var rng=new Random(7564);
            for(int trial=0;trial<100;trial++) {
                var e=NewEngine();
                for(int i=0;i<250;i++) {
                    switch(rng.Next(10))
                    {
                        case 0:e.Pause();break;
                        case 1:e.Resume();break;
                        case 2:e.Submit(true);break;
                        case 3:e.Submit(false);break;
                        case 4:e.Acknowledge();break;
                        case 5:e.Reply();break;
                        case 6:e.Block();break;
                        default:e.Tick(rng.Next(180));break;
                    }
                    Counts(e);
                    Check((!e.Alert || e.Waiting) && (!e.Arrived || e.Waiting),"state flags");
                    Check(e.CanPass==(!e.Paused && e.Seconds>=e.Record.Target),"pass flag");
                }
                e.Finish(e.CanPass);
                Counts(e);
            }
        });
        Console.WriteLine("LessonEngine: {0} passed, {1} failed.",passed,failed);
        return failed;
    }
}
