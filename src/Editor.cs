using System;
using System.Linq;
using System.Drawing;
using System.Collections.Generic;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Ui{
    public static readonly Color Ink=Color.FromArgb(31,49,64),Accent=Color.FromArgb(16,99,103);
    public static Button Button(string caption,EventHandler handler,bool primary=false){
        var b=new Button{Text=caption,AutoSize=true,Height=33,Padding=new Padding(8,1,8,1),FlatStyle=FlatStyle.Flat,BackColor=primary?Accent:Color.White,ForeColor=primary?Color.White:Ink,Margin=new Padding(3)};
        b.FlatAppearance.BorderColor=primary?Accent:Color.Silver;b.Click+=handler;return b;
    }
    public static Label Label(string text){return new Label{Text=text,AutoSize=true,Anchor=AnchorStyles.Left,Margin=new Padding(3,6,10,6)};}
    public static readonly Icon AppIcon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    public static void Style(Form f){f.Icon=AppIcon;f.Font=new Font("Malgun Gothic",10);f.ForeColor=Ink;f.BackColor=Color.White;f.StartPosition=FormStartPosition.CenterParent;f.AutoScaleMode=AutoScaleMode.Dpi;}
}

class GestureList:ListView{
    protected override void WndProc(ref Message message){
        const int LeftDoubleClick=0x0203;
        if(message.Msg==0x0201||message.Msg==LeftDoubleClick){
            int xy=unchecked((int)message.LParam.ToInt64());
            var hit=HitTest(unchecked((short)xy),unchecked((short)(xy>>16)));
            if(message.Msg==0x0201){
                if(hit.Item!=null&&(hit.Location&ListViewHitTestLocations.StateImage)!=0){
                    Focus();hit.Item.Selected=true;hit.Item.Focused=true;hit.Item.Checked=!hit.Item.Checked;
                    message.Result=IntPtr.Zero;return;
                }
                base.WndProc(ref message);return;
            }
            if(hit.Item!=null&&(hit.Location&ListViewHitTestLocations.StateImage)==0){
                hit.Item.Selected=true;hit.Item.Focused=true;
                BeginInvoke((Action)(()=>OnItemActivate(EventArgs.Empty)));
            }
            message.Result=IntPtr.Zero;
            return;
        }
        base.WndProc(ref message);
    }
}

partial class Editor:Form{
    readonly Desktop host;
    readonly ListView list=new GestureList{Dock=DockStyle.Fill,View=View.Details,FullRowSelect=true,CheckBoxes=true,MultiSelect=false,HideSelection=false,BorderStyle=BorderStyle.FixedSingle};
    readonly Button modify,remove;
    bool loading;
    const string RunPath=@"Software\Microsoft\Windows\CurrentVersion\Run";
    public Editor(Desktop desktop){
        host=desktop;Ui.Style(this);Text="StrokeDesk "+AppInfo.Version+" · 설정";ClientSize=new Size(740,560);MinimumSize=new Size(600,400);
        var tabs=new TabControl{Dock=DockStyle.Fill};Controls.Add(tabs);Padding=new Padding(12);
        var gestures=new TabPage("제스처"){BackColor=Color.White,Padding=new Padding(12)};var general=new TabPage("일반 설정"){BackColor=Color.White,Padding=new Padding(16)};tabs.TabPages.Add(gestures);tabs.TabPages.Add(general);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=49,Padding=new Padding(0,5,0,0)};
        bar.Controls.Add(Ui.Button("추가",(s,e)=>Edit(null),true));
        modify=Ui.Button("수정",(s,e)=>EditSelected());remove=Ui.Button("삭제",(s,e)=>DeleteSelected());bar.Controls.Add(modify);bar.Controls.Add(remove);
        list.Columns.Add("사용",64);list.Columns.Add("제스처",110);list.Columns.Add("실행 동작",240);list.Columns.Add("프로그램",175);
        gestures.Controls.Add(list);gestures.Controls.Add(bar);
        list.SelectedIndexChanged+=(s,e)=>SetButtons();list.ItemActivate+=(s,e)=>EditSelected();
        list.ItemCheck+=(s,e)=>{
            if(loading)return;
            var rules=host.Config.Rules.ToList();var old=(Rule)list.Items[e.Index].Tag;
            var updated=new Rule{App=old.App,Name=old.Name,Shortcut=old.Shortcut,Shape=old.Shape,Enabled=e.NewValue==CheckState.Checked};
            rules[rules.IndexOf(old)]=updated;
            if(Save(rules,host.Config.Distance,host.Config.Trail))list.Items[e.Index].Tag=updated;else e.NewValue=e.CurrentValue;
        };
        BuildGeneral(general);RefreshRules(null);
    }
    void SetButtons(){modify.Enabled=remove.Enabled=list.SelectedItems.Count==1;}
    void RefreshRules(Rule focus){
        loading=true;list.BeginUpdate();
        try{list.Items.Clear();foreach(var r in host.Config.Rules){
            var i=new ListViewItem(new[]{"",r.Shape,r.Name,Settings.Display(r.App)}){Tag=r,Checked=r.Enabled};
            list.Items.Add(i);if(r==focus){i.Selected=true;i.Focused=true;i.EnsureVisible();}
        }}finally{list.EndUpdate();loading=false;}SetButtons();
    }
    bool Save(List<Rule> rules,int distance,bool trail){return Save(rules,distance,trail,host.Config.Allowed.ToList());}
    bool Save(List<Rule> rules,int distance,bool trail,List<string> allowed){
        var next=new Settings{Version=host.Config.Version,Distance=distance,Trail=trail,Rules=rules,Allowed=allowed};
        try{next.Save();host.Config=next;return true;}catch(Exception ex){MessageBox.Show(this,ex.Message,"설정 저장",MessageBoxButtons.OK,MessageBoxIcon.Warning);return false;}
    }
    void EditSelected(){if(list.SelectedItems.Count==1)Edit((Rule)list.SelectedItems[0].Tag);}
    void Edit(Rule original){
        using(var dialog=new RuleDialog(host.Config,original)){
            dialog.Commit=r=>{
                var rules=host.Config.Rules.ToList();if(original==null)rules.Add(r);else rules[rules.IndexOf(original)]=r;
                if(!Save(rules,host.Config.Distance,host.Config.Trail))return false;RefreshRules(r);return true;
            };
            dialog.ShowDialog(this);
        }
    }
    void DeleteSelected(){
        if(list.SelectedItems.Count!=1)return;
        var r=(Rule)list.SelectedItems[0].Tag;
        if(MessageBox.Show(this,r.Shape+"  "+r.Name+" 항목을 삭제할까요?","제스처 삭제",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
        var rules=host.Config.Rules.ToList();rules.Remove(r);if(Save(rules,host.Config.Distance,host.Config.Trail))RefreshRules(null);
    }
    void BuildGeneral(TabPage page){
        var flow=new FlowLayoutPanel{Dock=DockStyle.Fill,FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoScroll=true};
        page.Controls.Add(flow);flow.Controls.Add(Ui.Label("한 방향을 인식할 최소 이동 거리 (픽셀)"));
        var distance=new NumericUpDown{Minimum=8,Maximum=96,Value=host.Config.Distance,Width=90};
        flow.Controls.Add(distance);
        var trail=new CheckBox{Text="마우스 궤적과 명령 표시",Checked=host.Config.Trail,AutoSize=true,Margin=new Padding(3,18,3,8)};
        var boot=new CheckBox{Text="Windows 로그인 시 실행",AutoSize=true};flow.Controls.Add(trail);flow.Controls.Add(boot);
        distance.ValueChanged+=(s,e)=>{if(!loading&&!Save(host.Config.Rules.ToList(),(int)distance.Value,host.Config.Trail)){loading=true;distance.Value=host.Config.Distance;loading=false;}};
        trail.Click+=(s,e)=>{if(!Save(host.Config.Rules.ToList(),host.Config.Distance,trail.Checked))trail.Checked=host.Config.Trail;};
        // 1.9.7: also honours (and clears) the on/off switch in Windows Settings > Apps > Startup.
        try{boot.Checked=Startup.Enabled();}
        catch(System.Security.SecurityException){boot.Enabled=false;}catch(UnauthorizedAccessException){boot.Enabled=false;}
        boot.Click+=(s,e)=>{try{if(boot.Checked)Startup.Enable();else Startup.Disable();}
            catch(Exception ex){boot.Checked=!boot.Checked;MessageBox.Show(this,ex.Message,"시작 설정");}};
        BuildAllowed(flow);
        flow.Controls.Add(new Label{Text="StrokeDesk 버전 "+AppInfo.Version,AutoSize=true,Margin=new Padding(3,24,3,4)});
        flow.Controls.Add(Ui.Button("업데이트 확인",(s,e)=>host.CheckUpdate(this)));
    }
}

partial class Editor{
    ListBox allowList;Button allowRemove;
    // 1.10: programs where "허용한 프로그램" gestures work. Programs not listed (and not browsers) keep the normal right drag.
    void BuildAllowed(FlowLayoutPanel flow){
        flow.Controls.Add(new Label{Text="허용 프로그램",AutoSize=true,Font=new Font(Font,FontStyle.Bold),Margin=new Padding(3,22,3,2)});
        flow.Controls.Add(new Label{Text="‘허용한 프로그램’으로 만든 제스처는 아래 목록의 프로그램에서만 동작합니다.\r\n목록에 없는 프로그램에서는 오른쪽 드래그가 원래대로 동작합니다. 브라우저는 따로 넣지 않아도 됩니다.",AutoSize=true,ForeColor=Color.DimGray,Margin=new Padding(3,0,3,6)});
        var row=new FlowLayoutPanel{AutoSize=true,WrapContents=false,Margin=new Padding(0)};
        allowList=new ListBox{Width=300,Height=120,IntegralHeight=false,SelectionMode=SelectionMode.One,BorderStyle=BorderStyle.FixedSingle,Margin=new Padding(3)};
        var buttons=new FlowLayoutPanel{AutoSize=true,FlowDirection=FlowDirection.TopDown,WrapContents=false,Margin=new Padding(6,0,0,0)};
        var pick=new ContextMenuStrip();
        pick.Items.Add("실행 중인 프로그램에서 선택…",null,(s,e)=>PickRunning());
        pick.Items.Add("프로그램 파일(exe) 찾아보기…",null,(s,e)=>PickFile());
        Button add=null;add=Ui.Button("추가 ▾",(s,e)=>pick.Show(add,new Point(0,add.Height)));
        allowRemove=Ui.Button("삭제",(s,e)=>RemoveAllowed());
        buttons.Controls.Add(add);buttons.Controls.Add(allowRemove);
        row.Controls.Add(allowList);row.Controls.Add(buttons);flow.Controls.Add(row);
        allowList.SelectedIndexChanged+=(s,e)=>allowRemove.Enabled=allowList.SelectedIndex>=0;
        RefreshAllowed(null);
    }
    void RefreshAllowed(string focus){
        allowList.BeginUpdate();allowList.Items.Clear();
        foreach(var a in host.Config.Allowed)allowList.Items.Add(a);
        if(allowList.Items.Count==0)allowList.Items.Add("(비어 있음)");
        allowList.Enabled=host.Config.Allowed.Count>0;
        allowList.EndUpdate();
        int i=focus==null?-1:host.Config.Allowed.FindIndex(a=>String.Equals(a,focus,StringComparison.OrdinalIgnoreCase));
        allowList.SelectedIndex=i;allowRemove.Enabled=i>=0;
    }
    internal bool AddAllowed(string exe){
        exe=(exe??"").Trim();if(exe.Length==0)return false;
        var allowed=host.Config.Allowed.ToList();
        if(allowed.Contains(exe,StringComparer.OrdinalIgnoreCase)){RefreshAllowed(exe);return false;}
        allowed.Add(exe);
        if(!Save(host.Config.Rules.ToList(),host.Config.Distance,host.Config.Trail,allowed))return false;
        RefreshAllowed(exe);return true;
    }
    void RemoveAllowed(){
        if(allowList.SelectedIndex<0||host.Config.Allowed.Count==0)return;
        string exe=host.Config.Allowed[allowList.SelectedIndex];
        var allowed=host.Config.Allowed.ToList();allowed.RemoveAt(allowList.SelectedIndex);
        if(Save(host.Config.Rules.ToList(),host.Config.Distance,host.Config.Trail,allowed))RefreshAllowed(null);
    }
    void PickFile(){
        using(var file=new OpenFileDialog{Filter="프로그램 (*.exe)|*.exe",Title="허용할 프로그램 선택"})
            if(file.ShowDialog(this)==DialogResult.OK)AddAllowed(System.IO.Path.GetFileName(file.FileName));
    }
    void PickRunning(){
        using(var dialog=new RunningPicker(host.Config.Allowed))
            if(dialog.ShowDialog(this)==DialogResult.OK&&dialog.Choice!=null)AddAllowed(dialog.Choice);
    }
}

// 1.10: list of programs that have a window open now, for the allow list.
class RunningPicker:Form{
    readonly ListBox list=new ListBox{Dock=DockStyle.Fill,IntegralHeight=false,BorderStyle=BorderStyle.FixedSingle};
    public string Choice;
    public RunningPicker(IEnumerable<string> allowed){
        Ui.Style(this);Text="실행 중인 프로그램";ClientSize=new Size(380,420);MinimumSize=new Size(320,300);MinimizeBox=MaximizeBox=false;ShowInTaskbar=false;
        Padding=new Padding(12);
        var bar=new FlowLayoutPanel{Dock=DockStyle.Bottom,AutoSize=true,FlowDirection=FlowDirection.RightToLeft,Padding=new Padding(0,6,0,0)};
        var cancel=Ui.Button("취소",(s,e)=>DialogResult=DialogResult.Cancel);
        var ok=Ui.Button("추가",(s,e)=>{if(list.SelectedItem!=null){Choice=(string)list.SelectedItem;DialogResult=DialogResult.OK;}},true);
        bar.Controls.Add(cancel);bar.Controls.Add(ok);CancelButton=cancel;AcceptButton=ok;
        Controls.Add(list);Controls.Add(bar);Controls.Add(new Label{Text="창이 열려 있는 프로그램입니다. 브라우저는 따로 넣지 않아도 됩니다.",Dock=DockStyle.Top,AutoSize=true,ForeColor=Color.DimGray,Padding=new Padding(0,0,0,6)});
        var skip=new HashSet<string>(allowed,StringComparer.OrdinalIgnoreCase);
        foreach(var name in Running().Where(n=>!skip.Contains(n)))list.Items.Add(name);
        if(list.Items.Count>0)list.SelectedIndex=0;
        ok.Enabled=list.Items.Count>0;
        list.DoubleClick+=(s,e)=>ok.PerformClick();
    }
    static List<string> Running(){
        int own=System.Diagnostics.Process.GetCurrentProcess().Id;
        var names=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach(var p in System.Diagnostics.Process.GetProcesses()){
            try{
                if(p.Id!=own&&p.MainWindowHandle!=IntPtr.Zero){
                    string file=Native.ProcessFile(p.Id);
                    if(file.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&!Settings.IsBrowser(file))names.Add(file);
                }
            }catch(Exception){}
            finally{p.Dispose();}
        }
        return names.ToList();
    }
}

class DrawPad:Panel{
    readonly int distance;readonly List<Point> trail=new List<Point>();Stroke stroke;MouseButtons held;
    public string Shape{get;private set;} public event EventHandler Changed;
    public DrawPad(int threshold,string shape){
        distance=threshold;Shape=shape;BackColor=Color.FromArgb(242,248,248);Cursor=Cursors.Cross;DoubleBuffered=true;Dock=DockStyle.Fill;
    }
    protected override void OnMouseDown(MouseEventArgs e){
        base.OnMouseDown(e);if(held!=MouseButtons.None||(e.Button!=MouseButtons.Left&&e.Button!=MouseButtons.Right))return;
        held=e.Button;Capture=true;trail.Clear();stroke=new Stroke(e.Location);Track(e.Location);
    }
    void Track(Point p){
        stroke.Move(p,distance);Shape=stroke.Shape;
        if(trail.Count==0||trail[trail.Count-1]!=p)trail.Add(p);
        if(Changed!=null)Changed(this,EventArgs.Empty);Invalidate();
    }
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(held!=MouseButtons.None)Track(e.Location);}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);if(e.Button!=held||stroke==null)return;Track(e.Location);held=MouseButtons.None;Capture=false;}
    protected override void OnMouseCaptureChanged(EventArgs e){base.OnMouseCaptureChanged(e);if(!Capture)held=MouseButtons.None;}
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);ControlPaint.DrawBorder(e.Graphics,ClientRectangle,Color.FromArgb(190,212,214),ButtonBorderStyle.Solid);
        if(trail.Count>1){e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;using(var pen=new Pen(Ui.Accent,4))e.Graphics.DrawLines(pen,trail.ToArray());}
        else TextRenderer.DrawText(e.Graphics,String.IsNullOrEmpty(Shape)?"여기에 마우스로 그리세요":Shape,Font,ClientRectangle,Ui.Accent,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
    }
}

class RuleDialog:Form{
    readonly Settings cfg;readonly Rule original;readonly ComboBox app=new ComboBox(),action=new ComboBox();
    readonly TextBox name=new TextBox(),shortcut=new TextBox();readonly DrawPad pad;readonly Label status=Ui.Label("");
    readonly Button save;readonly Label keyLabel=Ui.Label("단축키");
    readonly List<Rule> actions=Settings.Defaults().Rules;readonly int custom,unset;
    public Func<Rule,bool> Commit;
    public RuleDialog(Settings settings,Rule rule){
        cfg=settings;original=rule;Ui.Style(this);Text=rule==null?"제스처 추가":"제스처 수정";ClientSize=new Size(560,470);MinimumSize=new Size(490,430);
        var grid=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=2,RowCount=8,Padding=new Padding(16)};
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
        for(int i=0;i<8;i++)grid.RowStyles.Add(i==5?new RowStyle(SizeType.Percent,100):new RowStyle(SizeType.AutoSize));
        Controls.Add(grid);
        // 1.10: 모든 브라우저, 허용한 프로그램, then single programs already used.
        foreach(var p in new[]{Settings.Browsers,Settings.AllowedApps}.Concat(cfg.Rules.Select(r=>r.App)).Concat(cfg.Allowed).Distinct(StringComparer.OrdinalIgnoreCase))app.Items.Add(Settings.Display(p));
        var program=new TableLayoutPanel{Dock=DockStyle.Fill,AutoSize=true,ColumnCount=2};program.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));program.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        app.Dock=DockStyle.Fill;program.Controls.Add(app,0,0);
        program.Controls.Add(Ui.Button("찾아보기",(s,e)=>{using(var file=new OpenFileDialog{Filter="프로그램 (*.exe)|*.exe"})if(file.ShowDialog(this)==DialogResult.OK)app.Text=System.IO.Path.GetFileName(file.FileName);}),1,0);
        grid.Controls.Add(Ui.Label("프로그램"),0,0);grid.Controls.Add(program,1,0);
        action.DropDownStyle=ComboBoxStyle.DropDownList;foreach(var a in actions)action.Items.Add(a.Name);
        custom=action.Items.Add("사용자 지정 단축키");unset=action.Items.Add("동작 미지정");
        grid.Controls.Add(Ui.Label("실행 동작"),0,1);grid.Controls.Add(action,1,1);action.Dock=DockStyle.Fill;
        grid.Controls.Add(keyLabel,0,2);grid.Controls.Add(shortcut,1,2);shortcut.Dock=DockStyle.Fill;
        grid.Controls.Add(Ui.Label("표시 이름"),0,3);grid.Controls.Add(name,1,3);name.Dock=DockStyle.Fill;
        grid.Controls.Add(Ui.Label("마우스 버튼을 누르고 그리세요. 다시 그리면 방향이 바뀝니다."),0,4);grid.SetColumnSpan(grid.GetControlFromPosition(0,4),2);
        pad=new DrawPad(cfg.Distance,rule==null?"":rule.Shape);grid.Controls.Add(pad,0,5);grid.SetColumnSpan(pad,2);
        status.AutoSize=false;status.Dock=DockStyle.Fill;status.Height=32;grid.Controls.Add(status,0,6);grid.SetColumnSpan(status,2);
        var bar=new FlowLayoutPanel{AutoSize=true,Dock=DockStyle.Right,WrapContents=false};grid.Controls.Add(bar,0,7);grid.SetColumnSpan(bar,2);
        save=Ui.Button("저장",(s,e)=>{Rule r=Draft();if(Problem(r)==null&&Commit!=null&&Commit(r))DialogResult=DialogResult.OK;},true);
        var cancel=Ui.Button("취소",(s,e)=>DialogResult=DialogResult.Cancel);bar.Controls.Add(save);bar.Controls.Add(cancel);CancelButton=cancel;
        app.Text=Settings.Display(rule==null?Settings.Browsers:rule.App);int selected=rule==null?-1:actions.FindIndex(a=>String.Equals(a.Shortcut,rule.Shortcut,StringComparison.OrdinalIgnoreCase));
        action.SelectedIndex=selected>=0?selected:rule==null||String.IsNullOrWhiteSpace(rule.Shortcut)?unset:custom;
        name.Text=rule==null?"":rule.Name;shortcut.Text=rule==null?"":rule.Shortcut;
        action.SelectedIndexChanged+=(s,e)=>{name.Text=action.Text;UpdateState();};pad.Changed+=(s,e)=>UpdateState();app.TextChanged+=(s,e)=>UpdateState();shortcut.TextChanged+=(s,e)=>UpdateState();name.TextChanged+=(s,e)=>UpdateState();UpdateState();
    }
    Rule Draft(){
        int i=action.SelectedIndex;return new Rule{App=Settings.FromDisplay(app.Text),Shape=pad.Shape,Name=String.IsNullOrWhiteSpace(name.Text)?action.Text:name.Text.Trim(),Shortcut=i==custom?shortcut.Text.Trim():i==unset?"":actions[i].Shortcut,Enabled=original==null||original.Enabled};
    }
    string Problem(Rule r){
        if(String.IsNullOrEmpty(r.Shape))return "한 방향으로 조금 더 길게 그려 주세요.";
        var duplicate=cfg.Rules.FirstOrDefault(x=>x!=original&&String.Equals(x.App,r.App,StringComparison.OrdinalIgnoreCase)&&x.Shape==r.Shape);
        if(duplicate!=null)return Settings.Display(r.App)+"에서 ‘"+duplicate.Name+"’이 이 방향을 사용 중입니다.";
        if(action.SelectedIndex==custom&&r.Shortcut=="")return "단축키를 입력하거나 ‘동작 미지정’을 선택하세요.";
        try{new Settings{Rules=new List<Rule>{r}}.Validate();return null;}catch(Exception ex){return ex.Message;}
    }
    void UpdateState(){
        shortcut.Visible=keyLabel.Visible=action.SelectedIndex==custom;
        var r=Draft();string error=Problem(r);save.Enabled=error==null;status.Text=String.IsNullOrEmpty(r.Shape)?error:r.Shape+"    "+(error??r.Name);
        if(error==null&&r.App==Settings.AllowedApps&&cfg.Allowed.Count==0)status.Text+="    (허용 목록이 비어 있어요: 일반 설정에서 프로그램을 추가하세요)";
        status.ForeColor=error==null?Ui.Accent:Color.SaddleBrown;
    }
}

