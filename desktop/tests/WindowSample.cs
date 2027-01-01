using System.Windows.Forms;
class Sample{
 [System.STAThread]static void Main(){
    var trial=new Form{Text="FocusLock / 独立测试窗口",StartPosition=FormStartPosition.Manual,Left=140,Top=120,Width=740,Height=490};
    trial.Controls.Add(new Label{Text="FocusLock 窗口遮挡测试，稍后会自动关闭。",AutoSize=true,Left=40,Top=40});
    var end=new Timer{Interval=16000};end.Tick+=delegate{trial.Close();};end.Start();
    trial.Shown+=delegate{trial.Activate();};Application.Run(trial);
 }
}
