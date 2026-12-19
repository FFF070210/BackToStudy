using System;
using System.Windows.Forms;
class IsolatedStudySample:Form {
    protected override bool ShowWithoutActivation{ get {return true;} }
    protected override CreateParams CreateParams{get{var p=base.CreateParams;p.ExStyle|=0x08000000;return p;}}
    [STAThread]static void Main(){
        var sample=new IsolatedStudySample{ShowInTaskbar=false,Opacity=0,TopMost=false,StartPosition=FormStartPosition.Manual,Left=-27000,Top=-27000,Text="期末 · 抖音 · 模拟标题"};
        var cutoff=new Timer{Interval=12000};cutoff.Tick+=delegate{sample.Close();};cutoff.Start();
        sample.Shown+=delegate{Console.WriteLine(sample.Handle.ToInt64());};
        Application.Run(sample);
    }
}
