using System;
using System.Text;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.Diagnostics;
using System.Threading;
using Timer=System.Windows.Forms.Timer;
using UI=System.Windows.Automation;
[assembly:System.Reflection.AssemblyTitle("双栖 · 微信工作台")]
[assembly:System.Reflection.AssemblyVersion("2.0.0.0")]
[assembly:System.Reflection.AssemblyFileVersion("2.0.0.0")]
class Duo : Form {

 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct Data{
 public int size;public IntPtr h;public uint id,flags,msg;public IntPtr icon;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)]public string tip;
 public uint state,mask;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=256)]public string info;
 public uint timeout;
 [MarshalAs(UnmanagedType.ByValTStr,SizeConst=64)]public string title;
 public uint infoFlags;public Guid guid;public IntPtr balloon;}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern bool Shell_NotifyIcon(uint cmd,ref Data data);
 public static bool change(IntPtr h,Guid guid,bool hide){
 var data=new Data{size=Marshal.SizeOf(typeof(Data)),h=h,flags=8u|(guid==Guid.Empty?0u:32u),state=hide?1u:0u,mask=1,guid=guid};
 return Shell_NotifyIcon(1,ref data);}

 [DllImport("user32.dll")]static extern int SetWindowRgn(IntPtr w,IntPtr region,bool paint);
 [DllImport("user32.dll")]static extern int GetWindowRgn(IntPtr w,IntPtr region);
 [DllImport("gdi32.dll")]static extern IntPtr CreateRectRgn(int x,int y,int r,int b);
 [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
 [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int getStyle(IntPtr w,int what);
 [DllImport("user32.dll",EntryPoint="SetWindowLongW")]static extern int setStyle(IntPtr w,int what,int style);
 [DllImport("shell32.dll")]static extern int SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)]string id);
 const int taskMask=0x8040080;
 Dictionary<IntPtr,int> styles=new Dictionary<IntPtr,int>();
 Dictionary<IntPtr,Point> spots=new Dictionary<IntPtr,Point>();
 Dictionary<IntPtr,Guid> mutedIcons=new Dictionary<IntPtr,Guid>();
 bool leaveIcons;
 void icons(bool hide){
 try{
 if(!hide||leaveIcons){
 foreach(var kv in mutedIcons)change(kv.Key,kv.Value,false);
 mutedIcons.Clear();return;}
 if(get(0)==null||get(1)==null||!IsWindowVisible(get(0).h)||!IsWindowVisible(get(1).h)){
 if(mutedIcons.Count!=0)icons(false);return;}
 if(mutedIcons.Count==2&&mutedIcons.Keys.All(h=>slots.Any(s=>s!=null&&inProc(h,s.pid))))return;
 if(mutedIcons.Count>0)icons(false);
 var handles=slots.Select(s=>trayHandle(s.pid)).ToArray();
 if(handles.Contains(IntPtr.Zero))return;
 var known=new List<Guid>();
 using(var reg=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings")){
 if(reg!=null)foreach(var key in reg.GetSubKeyNames())using(var sub=reg.OpenSubKey(key)){
 Guid guid;if(sub==null||!String.Equals(sub.GetValue("ExecutablePath") as string,app,StringComparison.OrdinalIgnoreCase)||!Guid.TryParse(sub.GetValue("IconGuid") as string,out guid))continue;
 var id=new Id{size=Marshal.SizeOf(typeof(Id)),g=guid};R r;if(Shell_NotifyIconGetRect(ref id,out r)>=0)known.Add(guid);}}
 foreach(var h in handles){R r;if(trayRect(h,out r)&&change(h,Guid.Empty,true))mutedIcons[h]=Guid.Empty;}
 if(known.Count==1&&mutedIcons.Count==1){var h=handles.First(x=>!mutedIcons.ContainsKey(x));if(change(h,known[0],true))mutedIcons[h]=known[0];}
 if(mutedIcons.Count!=2)icons(false);
 }catch{if(hide)icons(false);}}
 void managed(Slot s,bool on){
 if(s==null||!s.valid)return;
 int ex=getStyle(s.h,-20),bits;
 if(on){
 if(!styles.ContainsKey(s.h))styles[s.h]=ex&taskMask;
 bits=parked?0x8000080:0x80;
 }else if(!styles.TryGetValue(s.h,out bits))return;
 if((ex&taskMask)!=bits){setStyle(s.h,-20,(ex&~taskMask)|bits);SetWindowPos(s.h,IntPtr.Zero,0,0,0,0,0x237);}
 if(!on)styles.Remove(s.h);
 task(s,!on);}
 Panel stage;
 [DllImport("user32.dll",SetLastError=true)]static extern IntPtr SetParent(IntPtr h,IntPtr p);
 [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,int flag);
 [DllImport("user32.dll")]static extern IntPtr SetFocus(IntPtr h);
 int trim,frameStyle;R original;
 const int frameMask=unchecked((int)0xC0CF0000);
 bool inside(Slot s){return s!=null&&s.valid&&GetAncestor(s.h,1)==stage.Handle;}
 bool mount(Slot s,R r){
 if(inside(s))return true;
 if(!s.valid||GetWindow(s.h,4)!=IntPtr.Zero)return false;
 original=r;frameStyle=getStyle(s.h,-16);trim=s.large?(int)(33*GetDpiForWindow(s.h)/96):0;
 resizeFor(r);stage.Visible=true;stage.BringToFront();
 setStyle(s.h,-16,(frameStyle&~frameMask)|0x40000000);
 SetParent(s.h,stage.Handle);
 if(!inside(s)){
 setStyle(s.h,-16,frameStyle);stage.Visible=false;trim=0;return false;}
 SetWindowPos(s.h,IntPtr.Zero,(stage.Width-r.W)/2,(stage.Height-r.H-trim)/2,r.W,r.H,0x270);
 RedrawWindow(s.h,IntPtr.Zero,IntPtr.Zero,0x485);
 return true;}
 void unclip(Slot s){
 if(s.valid){
 R r;GetWindowRect(s.h,out r);
 if(inside(s))SetParent(s.h,IntPtr.Zero);
 if(s.valid&& !inside(s)){
 setStyle(s.h,-16,(getStyle(s.h,-16)&~frameMask)|(frameStyle&frameMask));
 var a=Screen.FromControl(this).WorkingArea;
 int x=Math.Max(a.Left,Math.Min(a.Right-original.W,original.l)),y=Math.Max(a.Top,Math.Min(a.Bottom-original.H,original.t));
 SetWindowPos(s.h,IntPtr.Zero,x,y,original.W,original.H,0x274);
 RedrawWindow(s.h,IntPtr.Zero,IntPtr.Zero,0x485);}}
 trim=0;stage.Visible=false;}
 void rest(Slot s){
 if(s==null||!s.valid||!IsWindowVisible(s.h)||!IsWindowEnabled(s.h)||IsHungAppWindow(s.h))return;
 if(IsIconic(s.h)||IsZoomed(s.h)){ShowWindowAsync(s.h,4);return;}
 R r;if(!GetWindowRect(s.h,out r))return;
 var area=SystemInformation.VirtualScreen;
 if(!spots.ContainsKey(s.h))spots[s.h]=new Point(r.l,r.t);
 if(!styles.ContainsKey(s.h)||(getStyle(s.h,-20)&0x8000000)==0)managed(s,true);
 int x=area.Left-r.W-128,y=area.Top;
 if(r.l!=x||r.t!=y)SetWindowPos(s.h,new IntPtr(1),x,y,0,0,0x211);}
 void unpark(){
 minimizedToBar=false;layouts.Clear();parked=false;
 foreach(Slot s in slots){Point p;R r;
 if(s==null||!s.valid||!GetWindowRect(s.h,out r)||IsIconic(s.h))continue;
 if(styles.ContainsKey(s.h)&&(getStyle(s.h,-20)&0x8000000)!=0)managed(s,true);
 if(!spots.TryGetValue(s.h,out p)&&r.r>SystemInformation.VirtualScreen.Left)continue;
 if(!Screen.AllScreens.Any(sc=>sc.WorkingArea.Contains(p)))p=new Point(Screen.PrimaryScreen.WorkingArea.Left+60,Screen.PrimaryScreen.WorkingArea.Top+60);
 SetWindowPos(s.h,IntPtr.Zero,p.X,p.Y,0,0,0x215);}
 spots.Clear();}
 void mode(){
 if(attached!=null)independent(current);else showOne(current);}
 void releaseKeys(){
 if(!parked)return;
 var fore=GetForegroundWindow();
 if(slots.Any(s=>s!=null&&s.valid&&s.h==fore))SetForegroundWindow(FindWindow("Shell_TrayWnd",null));}
 void pulse(){
 if(parked){foreach(var s in slots)rest(s);releaseKeys();}
 else if(behind!=null&&behind.valid&&behind.large&&IsIconic(behind.h)&&attached!=null)backgroundOther();
 if(!realExit){icons(true);syncQuiet();}
 modeButton.Text=attached==null?"嵌入":"独显";}

 static string root=AppDomain.CurrentDomain.BaseDirectory;
 static string pathFile=Path.Combine(root,"weixin-path.txt");
 static string app=FindClient();
 static string FindClient(){
 try{if(File.Exists(pathFile)){var exe=File.ReadAllText(pathFile,Encoding.UTF8).Trim().Trim('"');if(clientPath(exe))return exe;}}catch(IOException){}catch(UnauthorizedAccessException){}
 foreach(var key in new[]{"HKEY_CURRENT_USER","HKEY_LOCAL_MACHINE"})foreach(var sub in new[]{@"\SOFTWARE\Tencent\Weixin",@"\SOFTWARE\WOW6432Node\Tencent\Weixin"}){
 try{string dir=Microsoft.Win32.Registry.GetValue(key+sub,"InstallPath",null) as string;if(!String.IsNullOrEmpty(dir)){
 string path=Path.Combine(dir,"Weixin.exe");if(clientPath(path))return path;}}catch(System.Security.SecurityException){}catch(IOException){}
 }
 foreach(string dir in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)}){
 string exe=Path.Combine(dir,"Tencent","Weixin","Weixin.exe");if(clientPath(exe))return exe;}
 return "";}
 static bool clientPath(string file){return !String.IsNullOrWhiteSpace(file)&&Path.IsPathRooted(file)&&Path.GetFileName(file).Equals("Weixin.exe",StringComparison.OrdinalIgnoreCase)&&File.Exists(file);}
 bool selectClient(){
 using(var dialog=new OpenFileDialog{Title="选择已安装的微信 4 客户端",Filter="微信 4|Weixin.exe",CheckFileExists=true,FileName="Weixin.exe"}){
 if(dialog.ShowDialog(this)!=DialogResult.OK||!clientPath(dialog.FileName))return false;
 app=dialog.FileName;try{File.WriteAllText(pathFile,app,Encoding.UTF8);}catch{note("已临时使用此路径，未能保存。");}
 return true;}}
 static string config=Path.Combine(root,"settings.txt");
 static string caption="双栖  ·  微信工作台";
 static string[] commands={"manager","main","second","pair","split","hide","restore","only","swap","repair","reset","min1","min2","hide1","hide2","quit","mode","alerts"};
 static EventWaitHandle[] events;
 static bool ValidExe(Process p){try{return string.Equals(p.MainModule.FileName,app,StringComparison.OrdinalIgnoreCase);}catch{return false;}}
 delegate bool Callback(IntPtr h,IntPtr l);
 [DllImport("user32.dll")]static extern bool EnumWindows(Callback cb,IntPtr l);
 [DllImport("user32.dll")]static extern int GetWindowThreadProcessId(IntPtr h,out int id);
 [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsZoomed(IntPtr h);
 [DllImport("user32.dll")]static extern bool IsWindowEnabled(IntPtr h);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern int GetClassName(IntPtr h,StringBuilder c,int n);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder c,int n);
 [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out R r);
 [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,int cmd);
 [DllImport("user32.dll")]static extern bool ShowWindowAsync(IntPtr h,int cmd);
 [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int ht,uint flags);
 [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool AllowSetForegroundWindow(int p);
 [DllImport("user32.dll")]static extern bool RegisterHotKey(IntPtr h,int id,uint mod,uint key);
 [DllImport("user32.dll")]static extern bool UnregisterHotKey(IntPtr h,int id);
 [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
 [DllImport("user32.dll")]static extern bool FlashWindow(IntPtr h,bool b);
 public struct R{public int l,t,r,b;public int W{get{return r-l;}} public int H{get{return b-t;}}}
 class Slot {
 public int pid;public long start;public IntPtr h;public bool large;
 public bool valid{get{int p;return h!=IntPtr.Zero&&GetWindowThreadProcessId(h,out p)!=0&&p==pid;}}
 public string Key{get{return pid+"-"+start;}}
 public string Status{get{return !valid?"未打开":!IsWindowVisible(h)?"已隐藏":IsIconic(h)?"已最小化":large?"窗口已打开":"登录窗口";}}
 }
 Slot[] slots=new Slot[2]; string[] remembered={"",""},names={"主号","小号"};
 bool keys=true,realExit,refreshing;DateTime launchDeadline;int expected=-1;
 Dictionary<string,R> previous=new Dictionary<string,R>();HashSet<string> hidden=new HashSet<string>();
 Dictionary<IntPtr,int> grouped=new Dictionary<IntPtr,int>();
 List<Slot> windows(){
 var procs=new Dictionary<int,long>();
 foreach(var p in Process.GetProcessesByName("Weixin"))using(p)try{if(ValidExe(p))procs[p.Id]=p.StartTime.ToFileTimeUtc();}catch{}
 var list=new Dictionary<int,Slot>();
 EnumWindows(delegate(IntPtr h,IntPtr l){
 int id;GetWindowThreadProcessId(h,out id);if(!procs.ContainsKey(id)||(GetWindow(h,4)!=IntPtr.Zero&&GetWindow(h,4)!=Handle))return true;
 var c=new StringBuilder(100);GetClassName(h,c,100);if(!c.ToString().StartsWith("Qt")||!c.ToString().Contains("QWindowIcon"))return true;
 var t=new StringBuilder(120);GetWindowText(h,t,120);
 if(!System.Text.RegularExpressions.Regex.IsMatch(t.ToString(),@"^(微信|Weixin|WeChat)(\s*[(（]\d+\+?[)）])?$"))return true;
 R r;if(!GetWindowRect(h,out r)||(!IsIconic(h)&&(r.W<230||r.H<260)))return true;
 Slot old;if(list.TryGetValue(id,out old)&&IsWindowVisible(old.h)&&(!IsWindowVisible(h)||old.large))return true;
 list[id]=new Slot{pid=id,h=h,start=procs[id],large=r.W>=550};return true;},IntPtr.Zero);
 if(inside(attached))list[attached.pid]=attached;return list.Values.OrderBy(x=>x.start).ToList();}
 void load(){
 try{var lines=File.ReadAllLines(config);if(lines.Length>=5){for(int i=0;i<2;i++){names[i]=lines[i];remembered[i]=lines[i+2];}keys=lines[4]=="1";}}catch{}
 }
 void save(){try{File.WriteAllLines(config,new[]{names[0],names[1],remembered[0],remembered[1],keys?"1":"0"},Encoding.UTF8);}catch{note("备注未保存，请检查安装目录的写入权限。");}}
 void scan(){
 if(refreshing)return;refreshing=true;
 try{
 var left=windows();bool changed=false;
 for(int i=0;i<2;i++){
 var old=slots[i];slots[i]=left.FirstOrDefault(x=>x.Key==remembered[i]);
 if(slots[i]!=null){if(old!=null&&old.Key==slots[i].Key&&IsIconic(slots[i].h))slots[i].large=old.large;left.Remove(slots[i]);}}
 if(expected>=0&&slots[expected]==null&&left.Count>0){slots[expected]=left[0];left.RemoveAt(0);}
 for(int i=0;i<2;i++){
 if(slots[i]==null&&left.Count>0){slots[i]=left[0];left.RemoveAt(0);}
 Slot s=slots[i];
 if(s!=null){
 if(remembered[i]!=s.Key){remembered[i]=s.Key;changed=true;}
 int n;if(s.valid&&(!grouped.TryGetValue(s.h,out n)||n!=i)){
 try{Grouping.Assign(s.h,i);grouped[s.h]=i;}catch{note("任务栏分组未生效，仍可用快捷键切换。");}}
 if(IsWindowVisible(s.h)&&!IsIconic(s.h)&&hidden.Remove(s.Key))task(s,behind==null||behind.h!=s.h);
 }
 if(cards[i]!=null){cards[i].AccessibleName="打开"+names[i];cards[i].Invalidate();}
 }
 if(changed){save();repaint();}
 for(int j=0;j<2;j++)if(banners[j]!=null&&(get(j)==null||get(j).Key!=banners[j].login))closeBanner(j);
 if(left.Count>0)note("检测到额外的微信窗口，仅管理已绑定的两个。");
 }finally{refreshing=false;}}
 Slot get(int i){var s=slots[i];return s!=null&&s.valid?s:null;}
 [ComImport,Guid("56FDF342-FD6D-11D0-958A-006097C9A090"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface ITaskbar {void HrInit();void AddTab(IntPtr h);void DeleteTab(IntPtr h);void ActivateTab(IntPtr h);void SetActiveAlt(IntPtr h);}
 void task(Slot s,bool visible){
 if(s==null||!s.valid)return;
 try{var t=(ITaskbar)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("56FDF344-FD6D-11D0-958A-006097C9A090")));
 try{t.HrInit();if(visible)t.AddTab(s.h);else t.DeleteTab(s.h);}finally{Marshal.ReleaseComObject(t);}}
 catch{note("任务栏未能更新，窗口仍可通过快捷键恢复。");}}
 void front(Slot s){
 if(s==null||!s.valid)return;
 if(!IsWindowVisible(s.h)){note("微信已自行收进托盘，请双击右下角的微信图标恢复。");
 tray.ShowBalloonTip(2500,"微信已收进系统托盘","请双击右下角对应的微信图标恢复，之后可用管理器的隐藏按钮。",ToolTipIcon.Info);return;}
 if(hidden.Remove(s.Key))task(s,true);
 if(IsIconic(s.h))ShowWindowAsync(s.h,9);
 if(!SetForegroundWindow(s.h))FlashWindow(s.h,true);}
 void hide(int i){var s=get(i);if(s==null||!IsWindowVisible(s.h))return;
 if(!IsWindowEnabled(s.h)){note("请先处理微信的弹窗。");return;}
 hidden.Add(s.Key);if(!IsIconic(s.h))ShowWindowAsync(s.h,7);
 later(270,()=>{if(s.valid&&hidden.Contains(s.Key)&&IsIconic(s.h))task(s,false);});}
 void mini(int i){var s=get(i);if(s!=null&&IsWindowEnabled(s.h)&&IsWindowVisible(s.h)){if(hidden.Remove(s.Key))task(s,true);ShowWindowAsync(s.h,7);}}
 Timer later(int ms,Action act){Timer t=new Timer{Interval=ms};t.Tick+=(a,b)=>{t.Stop();t.Dispose();if(!IsDisposed)act();};t.Start();return t;}
 bool pending,launching;
 void request(int i,Action done){
 scan();if(get(i)!=null){done();return;}
 if(launching){pending=false;note("微信正在启动，请稍候。");return;}
 if(DateTime.UtcNow<launchDeadline){pending=false;note("正在等待微信创建窗口，请稍后重试。");return;}
 if(!File.Exists(app)){
 if(!selectClient()){pending=false;note("未选择微信，请从更多菜单设置 Weixin.exe。");return;}
 scan();if(get(i)!=null){done();return;}}
 launching=true;expected=i;launchDeadline=DateTime.UtcNow.AddSeconds(16);
 try{var proc=Process.Start(new ProcessStartInfo(app){WorkingDirectory=Path.GetDirectoryName(app),UseShellExecute=false});proc.Dispose();}
 catch(Exception ex){expected=-1;launching=false;pending=false;note(ex.Message);return;}
 note("正在打开"+names[i]+"…");Timer t=new Timer{Interval=350};
 t.Tick+=(a,b)=>{scan();if(get(i)==null&&DateTime.UtcNow<launchDeadline)return;
 t.Stop();t.Dispose();expected=-1;launching=false;
 if(get(i)==null){pending=false;note("微信未返回新窗口。请先登录已打开的微信，再试一次。");return;}
 launchDeadline=DateTime.MinValue;later(500,()=>{scan();done();});};t.Start();}
 void showOne(int i){request(i,()=>select(i));}
 void pair(){if(pending||launching)return;pending=true;
 bool cold=get(0)==null&&get(1)==null;
 Action next=()=>request(1,()=>{pending=false;showPair();});
 request(0,()=>{if(cold){note("主号窗口已打开，正在等待微信初始化…");later(5000,next);}else next();});}
 [DllImport("user32.dll")]static extern IntPtr SendMessageTimeout(IntPtr h,int msg,IntPtr w,IntPtr l,int flags,int ms,out IntPtr result);
 [DllImport("user32.dll")]static extern bool RedrawWindow(IntPtr h,IntPtr rect,IntPtr region,int flags);
 static void place(Slot s,int x,int y,int w,int ht,bool fix=false){
 R r;if(!s.valid||!IsWindowVisible(s.h)||IsZoomed(s.h)||IsIconic(s.h)||!GetWindowRect(s.h,out r)||!IsWindowEnabled(s.h))return;
 bool size=r.W!=w||r.H!=ht;IntPtr result;
 if(size||fix)SendMessageTimeout(s.h,0x231,IntPtr.Zero,IntPtr.Zero,2,500,out result);
 try{SetWindowPos(s.h,IntPtr.Zero,x,y,w,ht,size?0x40u:0x41u);}
 finally{if(size||fix)SendMessageTimeout(s.h,0x232,IntPtr.Zero,IntPtr.Zero,2,500,out result);}
 if(fix||size)RedrawWindow(s.h,IntPtr.Zero,IntPtr.Zero,0x485);
 }
 void showPair(){scan();select(get(0)!=null?0:1);}
 void layout(bool fix=false){
 scan();if(!fix&&(get(0)==null||get(1)==null)){note("请先打开两个微信，再点击并排。");return;}
 var area=Screen.FromControl(this).WorkingArea;
 for(int i=0;i<2;i++){var s=get(i);if(s==null)continue;
 front(s);if(IsZoomed(s.h))ShowWindowAsync(s.h,9);}
 later(410,()=>{scan();bool single=get(0)==null||get(1)==null;
 if(Visible)Hide();
 for(int i=0;i<2;i++){
 var s=get(i);R r;if(s==null||IsIconic(s.h)||IsZoomed(s.h)||!GetWindowRect(s.h,out r))continue;
 if(!fix&&!previous.ContainsKey(s.Key))previous[s.Key]=r;
 int maxWidth=single?area.Width-32:area.Width/2-14;
 int w=s.large?Math.Min(fix?872:r.W,maxWidth):r.W;
 int ht=s.large?Math.Min(fix?700:r.H,area.Height-30):r.H;
 int x=single?area.Left+(area.Width-w)/2:area.Left+area.Width/2+(i==0?-w-6:6);
 int y=area.Top+(area.Height-ht)/2;
 if(fix&&s.large){previous.Remove(s.Key);place(s,x,y,w-12,ht-12,true);
 later(240,()=>place(s,x,y,w,ht,true));}
 else place(s,x,y,w,ht);
 }
 later(360,()=>front(get(0)??get(1)));note(fix?"已刷新窗口尺寸。":"左侧为"+names[0]+"，右侧为"+names[1]+"。");});}
 void restoreLayout(){
 if(previous.Count==0){note("暂无可还原的位置。请先使用左右并排。");return;}
 for(int i=0;i<2;i++){var s=get(i);R r;if(s!=null&&previous.TryGetValue(s.Key,out r)){
 front(s);later(300,()=>place(s,r.l,r.t,r.W,r.H));}}
 previous.Clear();note("已还原并排前记录的窗口位置。");}
 void swap(){if(get(0)==null||get(1)==null){note("请先打开两个微信再对调。");return;}
 closeBanners();string a=remembered[0];remembered[0]=remembered[1];remembered[1]=a;scan();save();note("已对调两个窗口，备注和快捷键保持原位。");}
 static Color ink=Color.FromArgb(23,48,52),muted=Color.FromArgb(79,102,106),jade=Color.FromArgb(0,123,92),blue=Color.FromArgb(46,89,188);
 static Color pale=Color.FromArgb(234,242,241);
 static Font font(float n,bool bold=false){return new Font("Microsoft YaHei UI",n,bold?FontStyle.Bold:FontStyle.Regular,GraphicsUnit.Pixel);}
 static Label label(Control p,string text,int x,int y,int w,int h,int size,Color c,bool bold=false){
 var l=new Label{Text=text,Bounds=new Rectangle(x,y,w,h),ForeColor=c,Font=font(size,bold),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};p.Controls.Add(l);return l;}
 static Button btn(Control p,string t,int x,int y,int w,int h,Action run,Color? bg=null,Color? fg=null){
 var b=new ActionButton{Text=t,Bounds=new Rectangle(x,y,w,h),Cursor=Cursors.Hand,FlatStyle=FlatStyle.Flat,ForeColor=fg??ink,BackColor=bg??pale,Font=font(14,true),UseMnemonic=false};b.FlatAppearance.BorderSize=0;b.Click+=(s,e)=>run();p.Controls.Add(b);return b;}
 [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]static extern IntPtr own(IntPtr h,int n,IntPtr value);
 [DllImport("user32.dll")]static extern bool IsHungAppWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool RegisterShellHookWindow(IntPtr h);
 [DllImport("user32.dll")]static extern bool DeregisterShellHookWindow(IntPtr h);
 [DllImport("user32.dll")]static extern int RegisterWindowMessage(string key);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern IntPtr FindWindow(string cls,string title);
 [StructLayout(LayoutKind.Sequential)]struct Id{public int size;public IntPtr h;public uint id;public Guid g;}
 [DllImport("shell32.dll")]static extern int Shell_NotifyIconGetRect(ref Id i,out R r);
 static string cls(IntPtr h){var b=new StringBuilder(120);GetClassName(h,b,120);return b.ToString();}
 static bool inProc(IntPtr h,int pid){int p;return h!=IntPtr.Zero&&GetWindowThreadProcessId(h,out p)!=0&&p==pid;}
 static IntPtr trayHandle(int pid){
 IntPtr found=IntPtr.Zero;EnumWindows((h,l)=>{if(inProc(h,pid)&&cls(h).EndsWith("WxTrayIconMessageWindowClass"))found=h;return true;},IntPtr.Zero);return found;}
 static bool trayRect(IntPtr h,out R r){var key=new Id{size=Marshal.SizeOf(typeof(Id)),h=h};return Shell_NotifyIconGetRect(ref key,out r)>=0;}
 static List<UI.AutomationElement> buttons(IntPtr h){
 if(h==IntPtr.Zero)return new List<UI.AutomationElement>();
 return UI.AutomationElement.FromHandle(h).FindAll(UI.TreeScope.Descendants,new UI.PropertyCondition(UI.AutomationElement.ClassNameProperty,"SystemTray.NormalButton")).Cast<UI.AutomationElement>().ToList();}
 static void invoke(UI.AutomationElement e){((UI.InvokePattern)e.GetCurrentPattern(UI.InvokePattern.Pattern)).Invoke();}
 static bool contains(UI.AutomationElement e,R r){return e.Current.BoundingRectangle.Contains((r.l+r.r)/2,(r.t+r.b)/2);}
 static bool wake(Slot s,Slot other){
 bool opened=false;UI.AutomationElement arrow=null;
 try{
 IntPtr h=trayHandle(s.pid),second=other==null?IntPtr.Zero:trayHandle(other.pid);
 if(h==IntPtr.Zero)return false;
 var bar=buttons(FindWindow("Shell_TrayWnd",null));
 Func<UI.AutomationElement,bool> wx=b=>new[]{"微信","Weixin","WeChat"}.Contains(b.Current.Name.Trim());
 R r,alt;
 var direct=trayRect(h,out r)?bar.FirstOrDefault(b=>wx(b)&&contains(b,r)):null;
 if(direct!=null&&s.valid){invoke(direct);return true;}
 IntPtr menu=FindWindow("TopLevelWindowForOverflowXamlIsland",null);
 if(!IsWindowVisible(menu)){
 arrow=bar.FirstOrDefault(b=>b.Current.AutomationId=="SystemTrayIcon"&&(b.Current.Name.Contains("隐藏的图标")||b.Current.Name.Contains("hidden icons")));
 if(arrow==null)return false;invoke(arrow);opened=true;Thread.Sleep(320);
 menu=FindWindow("TopLevelWindowForOverflowXamlIsland",null);}
 if(!IsWindowVisible(menu))return false;
 var all=buttons(menu).Concat(bar).Where(wx).ToList();
 var match=trayRect(h,out r)?all.FirstOrDefault(b=>contains(b,r)):null;
 if(match==null&&all.Count==2&&second!=IntPtr.Zero&&trayRect(second,out alt)&&all.Count(b=>contains(b,alt))==1)
 match=all.FirstOrDefault(b=>!contains(b,alt));
 if(match==null||!s.valid||IsWindowVisible(s.h))return false;
 invoke(match);Thread.Sleep(140);return true;
 }catch{return false;}finally{try{if(opened&&IsWindowVisible(FindWindow("TopLevelWindowForOverflowXamlIsland",null)))invoke(arrow);}catch{}}
 }
 int current=0,seq,shell;bool alerts=true,parked,adjusting;Slot attached;
 Dictionary<string,DateTime> notices=new Dictionary<string,DateTime>();
 Icon red;NotifyIcon tray;Label footer;Landing empty;Card[] cards=new Card[2];bool[] registered=new bool[3];string[] hot={"Alt + 1","Alt + 2","Ctrl + Alt + W"};
 ContextMenuStrip more;ToolTip tips=new ToolTip();
 bool flagged(int i){var s=get(i);return s!=null&&notices.ContainsKey(s.Key);}
 void repaint(){
 foreach(var c in cards)if(c!=null)c.Invalidate();
 if(fly!=null&&!fly.IsDisposed)foreach(var c in flycards)if(c!=null)c.Invalidate();if(tray==null)return;
 var a=Enumerable.Range(0,2).Where(flagged).Select(i=>names[i]).ToArray();
 tray.Icon=a.Length>0?red:Icon;tray.Text="双栖"+(a.Length==0?"  ·  微信工作台":"  ·  "+String.Join("、",a)+" 有新提醒");}
 // One gate per login. A changed badge is a new signal even while the card stays red.
 readonly Dictionary<string,string> titles=new Dictionary<string,string>();
 readonly Dictionary<string,long> lastSignal=new Dictionary<string,long>();
 readonly Dictionary<string,int> emptySamples=new Dictionary<string,int>();
 // The notification stays pending until the user opens this account or acknowledges it.
 readonly Banner[] banners=new Banner[2];
 class Banner:Form{
 readonly Timer timer=new Timer{Interval=12000};
 readonly Duo app;
 public readonly string login;
 readonly Label stamp;
 protected override bool ShowWithoutActivation{get{return true;}}
 protected override CreateParams CreateParams {get{var p=base.CreateParams;p.ExStyle|=0x08000080;return p;}}
 public Banner(Duo d,int i,string key){
 app=d;login=key;
 string account=d.names[i];Color accent=i==0?mint:sky;
 Text="双栖 · "+(i==0?"主号":"小号")+" 新提醒";AccessibleName=Text;
 FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;
 StartPosition=FormStartPosition.Manual;AutoScaleMode=AutoScaleMode.None;
 ClientSize=new Size(348,106);BackColor=accent;Cursor=Cursors.Hand;
 var panel=new Panel{BackColor=forest,Bounds=new Rectangle(4,1,343,104)};Controls.Add(panel);
 var brand=label(panel,"双栖    /    微信提醒",18,10,187,23,13,accent,true);
 stamp=label(panel,"",204,10,90,23,13,Color.FromArgb(190,213,209));
 var close=btn(panel,"×",301,5,35,32,()=>Close(),forest,Color.White);
 close.AccessibleName="关闭弹窗并保留红点";
 var name=label(panel,account,38,38,175,32,19,Color.White,true);
 var state=label(panel,"有新消息",38,69,168,22,14,Color.FromArgb(214,232,228));
 panel.Paint+=(s,e)=>{e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var brush=new SolidBrush(coral))e.Graphics.FillEllipse(brush,17,49,13,13);};
 Action go=()=>{
 int slot=Array.FindIndex(app.slots,x=>x!=null&&x.Key==login&&x.valid);
 Close();
 if(slot>=0&&!app.realExit)app.run(slot==0?"main":"second");
 };
 var open=btn(panel,"打开微信  →",214,45,111,40,go,accent,forest);
 open.AccessibleName="打开"+account;
 foreach(Control c in new Control[]{panel,brand,stamp,name,state})c.Click+=(s,e)=>go();
 timer.Tick+=(s,e)=>{if(!Bounds.Contains(Cursor.Position))Close();};
 FormClosed+=(s,e)=>{timer.Dispose();if(app.banners[i]==this)app.banners[i]=null;};
 }
 public void RefreshTime(DateTime at){
 stamp.Text=at.ToString("HH:mm:ss");timer.Stop();timer.Start();
 if(!Visible)Show();
 SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x13);
 }
 }
 void closeBanner(int i){if(banners[i]!=null)banners[i].Close();}
 void closeBanners(){closeBanner(0);closeBanner(1);}
 void displayBanner(int i,Slot s){
 if(banners[i]!=null&&banners[i].login!=s.Key)closeBanner(i);
 if(banners[i]==null){
 var b=banners[i]=new Banner(this,i,s.Key);
 var a=Screen.PrimaryScreen.WorkingArea;
 int y=a.Bottom-b.Height-12;
 var other=banners[1-i];
 if(other!=null&&other.Visible&&other.Top==y)y-=b.Height+8;
 b.Location=new Point(a.Right-b.Width-12,Math.Max(a.Top,y));
 }
 banners[i].RefreshTime(notices[s.Key]);
 }
 [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
 Icon alertIcon(){
 using(var bmp=new Bitmap(32,32)){
 using(var g=Graphics.FromImage(bmp)){
 g.SmoothingMode=SmoothingMode.AntiAlias;g.DrawIcon(Icon,new Rectangle(0,0,32,32));
 using(var ring=new SolidBrush(forest))g.FillEllipse(ring,15,0,17,17);
 using(var dot=new SolidBrush(Color.FromArgb(255,55,68)))g.FillEllipse(dot,17,1,14,14);
 }
 IntPtr h=bmp.GetHicon();try{using(var icon=Icon.FromHandle(h))return (Icon)icon.Clone();}finally{DestroyIcon(h);}
 }}
 void notify(int i,bool changed=false,bool silent=false){
 Slot s=get(i);if(s==null||!alerts||(!parked&&GetForegroundWindow()==s.h)||(inside(s)&&GetForegroundWindow()==Handle))return;
 if(flagged(i)&&!changed)return;
 long now=Stopwatch.GetTimestamp(),last;
 if(silent)return;
 notices[s.Key]=DateTime.Now;repaint();
 if(lastSignal.TryGetValue(s.Key,out last)&&now-last<Stopwatch.Frequency*1.35){
 if(banners[i]!=null)banners[i].RefreshTime(notices[s.Key]);return;}
 lastSignal[s.Key]=now;
 if(tray!=null&&!quiet())displayBanner(i,s);}
 void clear(int i){closeBanner(i);var s=get(i);if(s!=null&&notices.Remove(s.Key)){lastSignal.Remove(s.Key);repaint();}}
 void detach(bool minimize){
 var s=attached;attached=null;empty.Text="选择一个微信窗口，或用「一键双开」打开两个微信。";empty.Visible=true;modeButton.Text="嵌入";if(s!=null)unclip(s);
 if(s==null||!s.valid)return;
 if(GetWindow(s.h,4)==Handle)own(s.h,-8,IntPtr.Zero);
 if(minimize&&IsWindowVisible(s.h)&&IsWindowEnabled(s.h)){int n=Array.FindIndex(slots,x=>x!=null&&x.h==s.h);if(n>=0)hide(n);}
 else if(IsWindowVisible(s.h))task(s,true);}
 void align(){
 var s=attached;R r;
 if(!inside(s)||adjusting||!Visible||WindowState!=FormWindowState.Normal||!GetWindowRect(s.h,out r)||IsHungAppWindow(s.h))return;
 Point loc=stage.PointToClient(new Point(r.l,r.t));int x=(stage.Width-original.W)/2,y=(stage.Height-original.H-trim)/2;
 if(loc.X!=x||loc.Y!=y||r.W!=original.W||r.H!=original.H)SetWindowPos(s.h,IntPtr.Zero,x,y,original.W,original.H,0x214);}
 void resizeFor(R r){
 adjusting=true;
 var area=Screen.FromControl(this).WorkingArea;
 var size=new Size(Math.Min(area.Width-12,Math.Max(860,r.W+16)),Math.Max(568,r.H+119-trim));
 if(size!=ClientSize){
 var center=new Point(Left+Width/2,Top+Height/2);ClientSize=size;
 Location=new Point(Math.Max(area.Left,Math.Min(area.Right-Width,center.X-Width/2)),Math.Max(area.Top,Math.Min(area.Bottom-Height,center.Y-Height/2)));arrange();}
 adjusting=false;}
 void attach(int i,Slot s,int token,int tries){
 if(realExit||token!=seq||!s.valid||get(i)==null||get(i).h!=s.h||!Visible)return;
 if(!IsWindowVisible(s.h)||IsIconic(s.h)||IsZoomed(s.h)){
 if(tries>0){later(120,()=>attach(i,s,token,tries-1));return;}
 note("请从微信原生托盘打开该账号，再点上方标签。");return;}
 R r;if(!GetWindowRect(s.h,out r)||!IsWindowEnabled(s.h)||IsHungAppWindow(s.h)){note("请先处理微信弹窗，或等窗口恢复响应。");return;}
 var area=Screen.FromControl(this).WorkingArea;
 if(r.W+28>area.Width||r.H+158>area.Height){front(s);note("微信窗口较大，请缩小后再点账号标签。");return;}
 managed(s,true);
 if(!mount(s,r)){managed(s,false);front(s);note("无法嵌入，已独立显示。");return;}
 attached=s;hidden.Remove(s.Key);empty.Visible=false;align();task(s,false);modeButton.Text="独显";
 SetForegroundWindow(Handle);if(GetForegroundWindow()==Handle)SetFocus(s.h);backgroundOther();clear(i);repaint();probe(i);probe(1-i);note("当前  ·  "+names[i]+"      "+keyText(i)+"     /     "+keyText(2)+" 收起或恢复");
 }
 void select(int i){
 var s=get(i);if(s==null)return;
 if(attached!=null&&attached.valid&&!IsWindowEnabled(attached.h)){note("请先关闭微信弹窗。");return;}
 int token=++seq;current=i;unpark();
 if(attached!=null&&attached.h!=s.h)detach(false);
 if(behind!=null&&behind.h==s.h)behind=null;
 var other=get(1-i);
 if(other!=null&&IsWindowVisible(other.h)&&!IsIconic(other.h)&&IsWindowEnabled(other.h)){
 if(!other.large)hide(1-i);else if(IsZoomed(other.h)){ShowWindowAsync(other.h,4);behind=other;later(250,()=>{if(seq==token&&!parked)lower();});}
 else {behind=other;lower();}}
 Show();if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;Activate();repaint();
 if(!IsWindowVisible(s.h)){
 icons(false);note("正在从微信托盘唤起"+names[i]+"…");
 ThreadPool.QueueUserWorkItem(o=>{if(token!=seq||realExit)return;wake(s,other);try{BeginInvoke((Action)(()=>attach(i,s,token,12)));}catch(InvalidOperationException){}});
 return;}
 if(IsIconic(s.h)||IsZoomed(s.h))ShowWindowAsync(s.h,9);
 attach(i,s,token,12);}
 void settle(){
 if(attached==null||adjusting||parked||WindowState==FormWindowState.Minimized)return;
 var s=attached;
 if(behind!=null&&behind.valid&&GetForegroundWindow()==behind.h&&!IsIconic(behind.h)&&IsWindowVisible(behind.h)&&IsWindowEnabled(behind.h)&&s.valid&&IsWindowEnabled(s.h)){
 lower();SetForegroundWindow(Handle);}
 if(!inside(s)||!IsWindowVisible(s.h)||get(current)==null||get(current).h!=s.h){
 if(behind!=null){behind=null;hide(1-current);}detach(false);note("窗口已收起或切换，点上方账号重新打开。");return;}
 if(IsIconic(s.h)){minimizeDeck();return;}
 if(IsZoomed(s.h)){detach(false);note("微信已最大化，点上方账号重新嵌入。");return;}
 R r;if(GetWindowRect(s.h,out r)&&r.W>220&&r.H>240){
 var area=Screen.FromControl(this).WorkingArea;
 if(r.W+28>area.Width||r.H+158>area.Height){detach(false);note("微信已独立显示。");return;}
 align();}}
 // Keep the host visible to Explorer on minimize. Only explicit tray actions hide it.
 bool minimizedToBar;
 void stash(){parkDeck(false);}
 void minimizeDeck(){parkDeck(true);}
 void deckResized(){
 if(realExit||tray==null||adjusting)return;
 if(WindowState==FormWindowState.Minimized&&!parked){
 BeginInvoke((Action)(()=>{if(!realExit&&!parked&&WindowState==FormWindowState.Minimized)minimizeDeck();}));
 }else if(minimizedToBar&&parked&&WindowState==FormWindowState.Normal){
 BeginInvoke((Action)(()=>{
 if(realExit||!parked||!minimizedToBar||!Visible||WindowState!=FormWindowState.Normal)return;
 scan();present();
 }));
 }}
 void parkDeck(bool keepButton){
 if(parked){
 if(!keepButton){minimizedToBar=false;Hide();}
 return;}
 if(slots.Any(s=>s!=null&&s.valid&&!IsWindowEnabled(s.h))){
 if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
 note("请先处理微信弹窗。");return;}
 ++seq;layouts.Clear();parked=true;minimizedToBar=keepButton;behind=null;detach(false);
 foreach(var s in slots)rest(s);
 if(keepButton){if(WindowState!=FormWindowState.Minimized)WindowState=FormWindowState.Minimized;}
 else Hide();
 releaseKeys();
 later(230,()=>{if(parked){pulse();probe(0);probe(1);}});}

 static GraphicsPath round(Rectangle box,int radius){
 var p=new GraphicsPath();int a=2*radius;
 p.AddArc(box.X,box.Y,a,a,180,90);p.AddArc(box.Right-a,box.Y,a,a,270,90);p.AddArc(box.Right-a,box.Bottom-a,a,a,0,90);p.AddArc(box.X,box.Bottom-a,a,a,90,90);p.CloseFigure();return p;}
 static void text(Graphics g,string t,int x,int y,int w,int h,int size,Color c,bool bold=false){
 using(var f=font(size,bold))TextRenderer.DrawText(g,t,f,new Rectangle(x,y,w,h),c,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix);}
 static Color C(int rgb){return Color.FromArgb(255,(rgb>>16)&255,(rgb>>8)&255,rgb&255);}
 static Color forest=C(0x0d1c20),mint=C(0x64efca),coral=C(0xff7371),sky=C(0xabc5ff),smoke=C(0xa3b8b9),paper=C(0xf6fffd),panelBg=C(0x16292f),line=C(0x2b4146);
 static void fill(Graphics g,Color c,Rectangle b,int radius){
 using(var path=round(b,radius))using(var brush=new SolidBrush(c))g.FillPath(brush,path);}
 static void outline(Graphics g,Color c,Rectangle b,int radius){
 using(var path=round(b,radius))using(var p=new Pen(c))g.DrawPath(p,path);}
 static void center(Graphics g,string val,Rectangle area,int size,Color color,bool bold=false){
 using(var f=font(size,bold))TextRenderer.DrawText(g,val,f,area,color,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);}
 static void glyph(Graphics g,int x,int y,string symbol,Color color,int size){
 using(var f=new Font("Segoe MDL2 Assets",size,FontStyle.Regular,GraphicsUnit.Pixel))
 TextRenderer.DrawText(g,symbol,f,new Rectangle(x,y,22,22),color,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);}
 class ActionButton:Button{
 bool hover,pressed;
 public ActionButton(){DoubleBuffered=true;SetStyle(ControlStyles.ResizeRedraw,true);}
 protected override void OnMouseEnter(EventArgs e){base.OnMouseEnter(e);hover=true;Invalidate();}
 protected override void OnMouseLeave(EventArgs e){base.OnMouseLeave(e);pressed=hover=false;Invalidate();}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);pressed=true;Invalidate();}
 protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);pressed=false;Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
 var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent.BackColor);
 var b=new Rectangle(1,1,Width-3,Height-3);bool primary=BackColor==mint;
 if(Parent is Landing){var saved=g.Save();g.TranslateTransform(-Left,-Top);((Landing)Parent).wash(g);g.Restore(saved);}
 Color bg=pressed?ControlPaint.Dark(BackColor,.1f):hover?(primary?C(0x94ffe2):ControlPaint.Light(BackColor,.16f)):BackColor;
 fill(g,bg,b,9);if(Focused&&ShowFocusCues)outline(g,primary?forest:paper,new Rectangle(3,3,Width-7,Height-7),7);
 string symbol=Text=="一键双开"?"\uE710":Text=="提醒"?"\uEA8F":Text=="独显"?"\uE8A7":Text=="嵌入"?"\uE8A9":Text=="收起"?"\uE74B":Text=="···"?"\uE712":"";
 Color fg=Enabled?ForeColor:smoke;
 if(symbol=="")center(g,Text,ClientRectangle,13,fg,true);
 else if(Text=="···")glyph(g,Width/2-11,Height/2-11,symbol,fg,18);
 else {glyph(g,Width/2-(primary?41:29),Height/2-11,symbol,fg,15);
 center(g,Text,new Rectangle(22,0,Width-22,Height),13,fg,true);}
 }}
 class Drop:ProfessionalColorTable{
 public override Color ToolStripDropDownBackground{get{return panelBg;}}
 public override Color MenuItemSelected{get{return C(0x294e50);}}
 public override Color MenuItemBorder{get{return C(0x294e50);}}
 public override Color MenuBorder{get{return line;}}
 public override Color ImageMarginGradientBegin{get{return panelBg;}}
 public override Color ImageMarginGradientMiddle{get{return panelBg;}}
 public override Color ImageMarginGradientEnd{get{return panelBg;}}
 public override Color SeparatorDark{get{return line;}}
 public override Color SeparatorLight{get{return line;}}
 public override Color CheckBackground{get{return mint;}}
 }
 static ContextMenuStrip menu(){
 var m=new ContextMenuStrip{ForeColor=paper,BackColor=panelBg,Font=font(14),Renderer=new ToolStripProfessionalRenderer(new Drop()){RoundedEdges=false}};
 m.ItemAdded+=(a,b)=>{if(!(b.Item is ToolStripSeparator)){b.Item.ForeColor=paper;b.Item.Padding=new Padding(5,6,10,6);}};return m;}
 class Landing:Panel{
 readonly Duo d;
 public Landing(Duo host){d=host;DoubleBuffered=true;BackColor=C(0x11252a);SetStyle(ControlStyles.ResizeRedraw,true);
 var a=btn(this,"打开主号",0,0,145,44,()=>host.run("main"),mint,forest);
 var b=btn(this,"打开小号",0,0,145,44,()=>host.run("second"),C(0x24424b),paper);
 Resize+=(s,e)=>{a.Location=new Point(Width/2-151,Height/2+59);b.Location=new Point(Width/2+6,Height/2+59);};
 Paint+=(s,e)=>{string t="打开"+host.names[0],u="打开"+host.names[1];if(a.Text!=t)a.Text=t;if(b.Text!=u)b.Text=u;};
 }
 public void wash(Graphics g){
 int x=Width/2,y=Height/2;
 using(var p=new GraphicsPath()){p.AddEllipse(x-320,y-300,640,520);
 using(var b=new PathGradientBrush(p){CenterColor=C(0x1a393d),SurroundColors=new[]{BackColor}})g.FillPath(b,p);}}
 protected override void OnTextChanged(EventArgs e){base.OnTextChanged(e);Invalidate();}
 protected override void OnPaint(PaintEventArgs e){
 base.OnPaint(e);var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
 int x=Width/2,y=Height/2;
 wash(g);
 using(var p=new Pen(C(0x245052),1)){
 for(int j=0;j<2;j++)for(int i=0;i<4;i++){
 int dx=j==0?-1:1;
 g.DrawBezier(p,x+dx*84,y-74+i*5,x+dx*187,y-57+i*3,x+dx*171,y-148+i*12,x+dx*320,y-86+i*7);}
 }
 using(var brush=new SolidBrush(C(0x509889))){g.FillEllipse(brush,x-206,y-99,6,6);g.FillEllipse(brush,x+168,y-81,5,5);}
 g.DrawImage(d.logo.Image,new Rectangle(x-43,y-123,86,86));
 center(g,"双栖工作台",new Rectangle(0,y-26,Width,36),25,paper,true);
 center(g,Text,new Rectangle(20,y+15,Width-40,30),14,smoke);
 outline(g,line,new Rectangle(0,0,Width-1,Height-1),13);}
 }
 class Card:Control{
 readonly Duo d;readonly int n;bool hover;
 public Card(Duo form,int index){
 d=form;n=index;DoubleBuffered=true;Cursor=Cursors.Hand;AccessibleRole=AccessibleRole.PushButton;TabStop=true;
 SetStyle(ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);AccessibleName="打开"+d.names[n];
 Click+=(a,b)=>d.run(n==0?"main":"second");MouseEnter+=(a,b)=>{hover=true;Invalidate();};MouseLeave+=(a,b)=>{hover=false;Invalidate();};
 GotFocus+=(a,b)=>Invalidate();LostFocus+=(a,b)=>Invalidate();
 var m=menu();m.Items.Add("修改备注",null,(a,b)=>d.rename(n));m.Items.Add("独立打开",null,(a,b)=>d.independent(n));m.Items.Add("清除提醒",null,(a,b)=>d.clear(n));ContextMenuStrip=m;}
 protected override bool ProcessCmdKey(ref Message m,Keys k){if(k==Keys.Enter||k==Keys.Space){OnClick(EventArgs.Empty);return true;}return base.ProcessCmdKey(ref m,k);}
 protected override void OnPaint(PaintEventArgs e){
 var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent.BackColor);
 bool popup=Parent==d.fly,unread=d.flagged(n);Slot s=d.get(n);bool active=s!=null&&d.attached!=null&&d.attached.h==s.h;
 Color tone=n==0?mint:sky;
 var frame=new Rectangle(1,1,Width-3,Height-3);
 fill(g,hover?C(0x263f45):active?(n==0?C(0x193b37):C(0x1d314b)):panelBg,frame,12);
 outline(g,Focused&&ShowFocusCues?paper:active?tone:hover?smoke:line,frame,12);
 int y=Height/2;
 using(var brush=new SolidBrush(tone))g.FillEllipse(brush,13,y-16,32,32);
 center(g,(n+1).ToString(),new Rectangle(13,y-16,32,31),17,forest,true);
 int keyspace=d.keys&&!unread&&Width>=192&&d.names[n].Length<6?51:10;
 string state=unread?"新提醒  "+d.notices[s.Key].ToString("HH:mm:ss"):s==null?"点击启动":popup?(d.alerts?"暂无新提醒":"提醒已关闭"):active?"正在显示":!s.large&&!IsIconic(s.h)?"等待登录":"已打开";
 text(g,d.names[n],55,y-22,Width-55-(unread?25:keyspace),23,15,paper,true);
 text(g,state,55,y+1,Width-63,20,12,unread?C(0xffaaa5):active?tone:smoke);
 if(unread){using(var b=new SolidBrush(coral))g.FillEllipse(b,Width-23,y-5,10,10);}
 else if(keyspace>10){var box=new Rectangle(Width-51,y-10,40,20);outline(g,C(0x406065),box,5);center(g,"Alt "+(n+1),box,11,smoke);}
 }}
 string keyText(int i){return !keys?"快捷键已关闭":registered[i]?hot[i]:hot[i]+" 已占用";}
 void note(string msg){if(footer!=null)footer.Text=msg;}
 void rename(int i){
 using(var f=new Form{Text="修改本地备注",Size=new Size(334,173),FormBorderStyle=FormBorderStyle.FixedDialog,Font=font(14),StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false}){
 label(f,"最多 8 个字，仅在管理器里显示",17,9,285,30,13,muted);
 var input=new TextBox{Text=names[i],MaxLength=8,Bounds=new Rectangle(18,42,281,30)};f.Controls.Add(input);
 f.AcceptButton=btn(f,"保存",199,82,100,33,()=>{if(input.Text.Trim()!=""){names[i]=input.Text.Trim();save();scan();repaint();empty.Invalidate();f.Close();}},jade,Color.White);
 f.CancelButton=btn(f,"取消",93,82,96,33,()=>f.Close());
 f.ShowDialog(this);}}
 void refreshKeys(){
 for(int k=0;k<3;k++){if(registered[k])UnregisterHotKey(Handle,71+k);registered[k]=keys&&RegisterHotKey(Handle,71+k,k==2?0x4003u:0x4001u,k==2?87u:(uint)(49+k));}
 repaint();}
 protected override void WndProc(ref Message m){
 if(m.Msg==0x112&&(m.WParam.ToInt64()&0xfff0)==0xf020&&tray!=null){minimizeDeck();return;}
 if(shell!=0&&m.Msg==shell&&m.WParam.ToInt64()==0x8006){
 for(int i=0;i<2;i++){var s=get(i);if(s!=null&&s.h==m.LParam){long last;if(!lastSignal.TryGetValue(s.Key,out last)||Stopwatch.GetTimestamp()-last>Stopwatch.Frequency*4)notify(i,true);}}}
 if(m.Msg==0x312){int n=m.WParam.ToInt32()-71;if(n>=0&&n<3)run(n<2?commands[n+1]:"toggle");return;}
 base.WndProc(ref m);}
 void present(){int i=get(current)!=null?current:get(0)!=null?0:1;
 if(get(i)!=null)select(i);else{minimizedToBar=false;parked=false;Show();WindowState=FormWindowState.Normal;Activate();}}
 void independent(int i){++seq;unpark();releaseOther();detach(false);current=i;
 var other=get(1-i);if(other!=null&&IsWindowVisible(other.h)&&!IsIconic(other.h)){behind=other;lower();managed(other,true);}
 managed(get(i),false);empty.Text=names[i]+" 已独显，点上方「嵌入」返回";request(i,()=>{var s=get(i);if(s==null)return;if(!IsWindowVisible(s.h)){select(i);return;}front(s);note("点击上方账号可重新嵌入。");});}
 void run(string cmd){
 if(realExit)return;
 try{scan();if((launching||pending)&&cmd!="manager"&&cmd!="quit"){note("正在启动微信，请稍候。");return;}
 switch(cmd){
 case "alerts":popup();break;case "mode":mode();break;case "manager":present();break;
 case "main":showOne(0);break;
 case "second":showOne(1);break;
 case "pair":pair();break;
 case "split":case "repair":++seq;unpark();releaseOther();detach(false);foreach(var slot in slots)managed(slot,false);layout(cmd=="repair");break;
 case "swap":unpark();releaseOther();detach(false);swap();present();break;
 case "reset":unpark();foreach(var slot in slots)managed(slot,false);releaseOther();detach(false);restoreLayout();break;
 case "only":showOne(0);break;
 case "min1":case "min2":case "hide1":case "hide2":int n=cmd.EndsWith("1")?0:1;if(n==current)detach(false);hide(n);break;
 case "toggle":if(Visible&&!parked)stash();else present();break;
 case "hide":stash();break;
 case "restore":present();break;
 case "quit":realExit=true;Close();break;}
 }catch(Exception ex){pending=false;launching=false;note(ex.Message);}}
 Form fly;
 [DllImport("user32.dll")]static extern bool PrintWindow(IntPtr h,IntPtr dc,int flags);
 [DllImport("user32.dll")]static extern uint GetDpiForWindow(IntPtr h);
 Card[] flycards=new Card[2];
 HashSet<string> checking=new HashSet<string>();
 Dictionary<string,int> marks=new Dictionary<string,int>();
 // Compare only layout while the client is parked. Keep neither pixels nor message text.
 class LayoutMark{
 public int width,height,divider,limit,left,right,pattern;
 public bool SameFrame(LayoutMark o){return o!=null&&width==o.width&&height==o.height&&divider==o.divider&&limit==o.limit;}
 }
 class LayoutState{
 public LayoutMark last,candidate;
 public bool Update(LayoutMark sample){
 if(sample==null){candidate=null;return false;}
 if(!sample.SameFrame(last)){last=sample;candidate=null;return false;}
 if(last.pattern==sample.pattern){candidate=null;return false;}
 if(candidate==null||!sample.SameFrame(candidate)||candidate.pattern!=sample.pattern){candidate=sample;return false;}
 var before=last;last=sample;candidate=null;
 // A bottom-most left row is incoming. Ignore removals and right-side sends.
 return sample.left>0&&sample.left>sample.right&&sample.left>=before.left-3;
 }}
 readonly Dictionary<string,LayoutState> layouts=new Dictionary<string,LayoutState>();
 static LayoutMark ReadLayout(Bitmap bmp,int dpi){
 int w=bmp.Width,h=bmp.Height;
 int split=0,limit=0;
 int jump=Math.Max(3,6*dpi/96);
 int top=85*dpi/96;
 int end=h-68*dpi/96;
 if(end-top<160||w<520*dpi/96)return null;
 for(int x=150*dpi/96;x<Math.Min(w-280*dpi/96,545*dpi/96);x++){
 if(Math.Abs(bmp.GetPixel(x,top).G-bmp.GetPixel(x-1,top).G)<5)continue;
 int n=0,good=0;
 for(int y=top;y<end;y+=jump){n++;if(Math.Abs(bmp.GetPixel(x,y).G-bmp.GetPixel(x-1,y).G)>4)good++;}
 if(good*100>=n*78){split=x;break;}}
 if(split==0)return null;
 for(int y=end;y>Math.Max(top+40,h*42/100);y--){
 int xp=w-94*dpi/96;
 if(Math.Abs(bmp.GetPixel(xp,y).G-bmp.GetPixel(xp,y-1).G)<5)continue;
 int good=0;
 for(int z=0;z<20;z++){
 int x=split+(w-split)*(z+2)/24;
 if(Math.Abs(bmp.GetPixel(x,y).G-bmp.GetPixel(x,y-1).G)>4)good++;}
 if(good>=18){limit=y;break;}}
 if(limit==0)return null;
 var sample=new LayoutMark{width=w,height=h,divider=split,limit=limit,pattern=17};
 // Sample three points in each avatar margin relative to the adjacent background.
 int[] lengths=new int[2];int step=Math.Max(1,2*dpi/96);
 for(int y=top;y<limit-4*dpi/96;y+=step){
 int mask=0;
 for(int side=0;side<2;side++){
 int baseX=side==0?split:w;
 int sign=side==0?1:-1;
 Color bg=bmp.GetPixel(baseX+sign*(side==0?10:23)*dpi/96,y);
 int hits=0;
 for(int j=0;j<3;j++){
 int dx=side==0?26+j*11:48+j*10;
 Color c=bmp.GetPixel(baseX+sign*dx*dpi/96,y);
 if(Math.Max(Math.Abs(c.R-bg.R),Math.Max(Math.Abs(c.G-bg.G),Math.Abs(c.B-bg.B)))>12)hits++;}
 if(hits>=2){mask|=1<<side;lengths[side]++;}else lengths[side]=0;
 if(lengths[side]*step>=14*dpi/96){
 if(side==0)sample.left=y;else sample.right=y;}
 }
 sample.pattern=unchecked(sample.pattern*31+mask);
 }
 return sample;
 }

 static int badge(Slot s,bool checkLayout,out LayoutMark shapeMark){
 shapeMark=null;
 if(!s.valid||!IsWindowVisible(s.h)||IsIconic(s.h)||IsHungAppWindow(s.h))return -1;
 int dpi=(int)GetDpiForWindow(s.h);if(dpi<96||dpi>288)return -1;
 R box;int w=59*dpi/96,h=122*dpi/96;
 if(checkLayout&&GetWindowRect(s.h,out box)&&box.W>=550&&box.H>=360&&box.W<=3000&&box.H<=2200){w=box.W;h=box.H;}
 using(var bmp=new Bitmap(w,h,System.Drawing.Imaging.PixelFormat.Format32bppRgb)){
 using(var g=Graphics.FromImage(bmp)){IntPtr dc=g.GetHdc();try{
 if(!s.valid||!PrintWindow(s.h,dc,3))return -1;
 }finally{g.ReleaseHdc(dc);}}
 if(checkLayout&&w>=550)shapeMark=ReadLayout(bmp,dpi);
 int red=0,lit=0,shape=17;
 for(int y=90;y<121;y++)for(int x=24;x<58;x++){
 Color c=bmp.GetPixel(x*dpi/96,y*dpi/96);
 if(c.R+c.G+c.B>15)lit++;
 bool dot=c.R>216&&c.G<120&&c.B<135&&Math.Abs((int)c.B-c.G)<35;
 if(dot){red++;shape=unchecked(shape*31+x+61*y);}}
 if(lit<100)return -1;return red>=20?(shape&0x7fffffff)|1:0;}}
 void observe(int i,Slot s,int value){
 int previous;bool known=marks.TryGetValue(s.Key,out previous);
 if(value<0)return;
 if(value==0&&previous>0){
 int count;emptySamples.TryGetValue(s.Key,out count);
 if(count==0){emptySamples[s.Key]=1;return;}
 // Reset only the detection baseline. A delayed repaint must not acknowledge a notification.
 }
 emptySamples.Remove(s.Key);
 marks[s.Key]=value;
 if(value>0&&value!=previous)notify(i,true,!known&&uptime.ElapsedMilliseconds<3000);
 }
 readonly Stopwatch uptime=Stopwatch.StartNew();
 void probe(int i){
 var s=get(i);if(!alerts||s==null||!s.large||!IsWindowVisible(s.h)||IsIconic(s.h)||!checking.Add(s.Key))return;
 bool watching=observeLayout&&(parked||(behind!=null&&behind.h==s.h&&GetForegroundWindow()!=s.h));
 int generation=seq;
 ThreadPool.QueueUserWorkItem(o=>{int value=-1;LayoutMark layout=null;try{value=badge(s,watching,out layout);}catch{}
 try{BeginInvoke((Action)(()=>{
 checking.Remove(s.Key);
 if(!alerts||realExit||value<0||!s.valid||get(i)==null||get(i).Key!=s.Key)return;
 if(generation!=seq)return;
 observe(i,s,value);
 if(observeLayout&&watching&&(parked||(behind!=null&&behind.h==s.h))){
 LayoutState history;
 if(!layouts.TryGetValue(s.Key,out history))layouts[s.Key]=history=new LayoutState();
 if(history.Update(layout))notify(i,true);
 }else layouts.Remove(s.Key);
 }));}catch(InvalidOperationException){}});
 }
 void popup(){
 if(fly!=null&&!fly.IsDisposed){fly.Close();return;}
 scan();closeBanners();showPopup();probe(0);probe(1);}
 void showPopup(){
 var f=fly=new Form{Text="双栖  ·  消息提醒",FormBorderStyle=FormBorderStyle.None,ShowInTaskbar=false,TopMost=true,BackColor=forest,ClientSize=new Size(336,250),StartPosition=FormStartPosition.Manual};
 var area=Screen.FromPoint(Cursor.Position).WorkingArea;f.Location=new Point(Math.Max(area.Left,Math.Min(Cursor.Position.X-168,area.Right-344)),area.Bottom-262);
 if(Visible&&Bounds.Contains(Cursor.Position))f.Location=new Point(Math.Max(area.Left,Math.Min(Right-348,area.Right-344)),Math.Min(area.Bottom-262,Top+104));
 label(f,"消息提醒",19,9,172,33,17,paper,true);
 btn(f,"工作台",207,10,67,35,()=>{f.Close();run("manager");},panelBg,mint);
 var close=btn(f,"×",280,10,40,35,()=>f.Close(),panelBg,paper);close.AccessibleName="关闭消息提醒";
 f.CancelButton=close;
 for(int i=0;i<2;i++){int k=i;var c=flycards[i]=new Card(this,k){Bounds=new Rectangle(14,53+73*i,308,66)};
 c.ContextMenuStrip.Dispose();c.ContextMenuStrip=null;c.Click+=(a,b)=>{if(!f.IsDisposed)f.Close();};f.Controls.Add(c);}
 label(f,!alerts?"提醒已关闭":quiet()?"弹窗静音中":"点击账号打开微信",19,202,171,36,13,smoke);
 btn(f,"清除提醒",222,202,100,36,()=>{clear(0);clear(1);},forest,mint);
 f.Deactivate+=(a,b)=>{if(!f.IsDisposed)f.Close();};f.Show();f.Activate();}
 // Keep the inactive Qt surface at its original size below the opaque deck.
 Slot behind;
 void lower(){
 var s=behind;R r;if(s==null||!Visible||parked||!s.valid||!IsWindowVisible(s.h)||IsIconic(s.h)||IsZoomed(s.h)||!GetWindowRect(s.h,out r))return;
 if(r.W>ClientSize.Width||r.H>ClientSize.Height-8){rest(s);return;}
 Point p=PointToScreen(new Point((ClientSize.Width-r.W)/2,(ClientSize.Height-r.H)/2));
 SetWindowPos(s.h,Handle,p.X,p.Y,0,0,0x411);}
 void backgroundOther(){
 Slot s=get(1-current);
 if(s==null||!IsWindowVisible(s.h)||IsZoomed(s.h)||!IsWindowEnabled(s.h))return;
 if(IsIconic(s.h)){
 int token=seq;ShowWindowAsync(s.h,4);
 later(160,()=>{if(seq!=token||parked||attached==null||!s.valid||IsIconic(s.h))return;scan();
 if(get(1-current)!=null&&get(1-current).h==s.h){if(get(1-current).large){backgroundOther();probe(1-current);}else hide(1-current);}});
 return;}
 if(!s.large)return;
 behind=s;lower();managed(s,true);}
 void releaseOther(){
 var s=behind;behind=null;if(s!=null&&s.valid&&IsWindowVisible(s.h))managed(s,false);}
 void makeTray(){
 tray=new NotifyIcon{Icon=Icon,Text="双栖  ·  微信工作台",Visible=true};
 var m=menu();m.Items.Add("打开双栖",null,(s,e)=>run("manager"));m.Items.Add("-");
 var main=m.Items.Add("主号",null,(s,e)=>run("main"));var second=m.Items.Add("小号",null,(s,e)=>run("second"));
 m.Opening+=(s,e)=>{main.Text=(flagged(0)?"●  ":"")+names[0];second.Text=(flagged(1)?"●  ":"")+names[1];};
 m.Items.Add("一键双开",null,(s,e)=>run("pair"));m.Items.Add("全部收起",null,(s,e)=>stash());m.Items.Add("-");
 m.Items.Add("退出双栖（保留微信）",null,(s,e)=>run("quit"));tray.ContextMenuStrip=m;
 tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)popup();};
 tray.BalloonTipClicked+=(s,e)=>{popup();};}
 Button pairButton,opts,fold,messages,modeButton;PictureBox logo;
 void arrange(){
 if(footer==null)return;int w=ClientSize.Width,h=ClientSize.Height,span=(w-538)/2;
 for(int i=0;i<2;i++)cards[i].SetBounds(120+(span+8)*i,12,span,61);
 modeButton.SetBounds(w-400,21,78,43);messages.SetBounds(w-318,21,78,43);
 pairButton.SetBounds(w-236,21,102,43);fold.SetBounds(w-130,21,76,43);opts.SetBounds(w-50,21,40,43);
 stage.SetBounds(11,87,w-22,h-122);footer.SetBounds(16,h-32,w-170,31);empty.SetBounds(12,87,w-24,h-124);
 quietButton.SetBounds(w-144,h-33,132,30);}
 void checkAlerts(){
 for(int i=0;i<2;i++){Slot s=get(i);if(s==null)continue;
 if(!alerts)continue;
 if(!parked&&IsWindowVisible(s.h)&&!IsIconic(s.h)&&(GetForegroundWindow()==s.h||(inside(s)&&GetForegroundWindow()==Handle)))clear(i);
 var name=new StringBuilder(100);GetWindowText(s.h,name,100);
 string title=System.Text.RegularExpressions.Regex.Match(name.ToString(),@"[(（][1-9]\d*\+?[)）]").Value;
 string last;bool known=titles.TryGetValue(s.Key,out last);titles[s.Key]=title;
 if(title.Length>0&&title!=last)notify(i,true,!known&&uptime.ElapsedMilliseconds<3000);}
 }
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr h,int key,ref int value,int length);
 protected override void OnHandleCreated(EventArgs e){
 base.OnHandleCreated(e);
 try{int dark=1;DwmSetWindowAttribute(Handle,20,ref dark,4);int color=forest.R+(forest.G<<8)+(forest.B<<16);DwmSetWindowAttribute(Handle,35,ref color,4);}catch(EntryPointNotFoundException){}
 }
 bool observeLayout=true;DateTime quietUntil;
 bool quiet(){return quietUntil>DateTime.UtcNow;}
 void toggleQuiet(){
 quietUntil=quiet()?DateTime.MinValue:DateTime.UtcNow.AddMinutes(30);
 if(quiet())closeBanners();syncQuiet();note(quiet()?"30 分钟内只显示红点，保留微信自身提醒。":"已恢复双栖提醒横幅。");}
 void syncQuiet(){
 if(quietButton==null)return;
 quietButton.Text=quiet()?"恢复弹窗  ·  "+Math.Ceiling((quietUntil-DateTime.UtcNow).TotalMinutes)+" 分钟":"静音 30 分钟";
 quietButton.Enabled=alerts;
 }
 Button quietButton;
 Duo(string start,bool services=true){
 if(services)load();DoubleBuffered=true;Text=caption;Icon=new Icon(root+"Nest.ico");red=alertIcon();Font=font(14);AutoScaleMode=AutoScaleMode.None;ClientSize=new Size(Math.Min(978,Screen.PrimaryScreen.WorkingArea.Width-12),Math.Min(730,Screen.PrimaryScreen.WorkingArea.Height-44));
 BackColor=forest;StartPosition=FormStartPosition.CenterScreen;MaximizeBox=false;FormBorderStyle=FormBorderStyle.FixedSingle;
 logo=new PictureBox{Image=Image.FromFile(root+"Nest.png"),SizeMode=PictureBoxSizeMode.Zoom,Bounds=new Rectangle(14,23,39,39)};Controls.Add(logo);
 label(this,"双栖",58,17,62,31,20,paper,true);
 label(this,"N E S T",59,45,60,19,10,mint,true);
 for(int k=0;k<2;k++)Controls.Add(cards[k]=new Card(this,k));
 modeButton=btn(this,"嵌入",0,0,60,40,mode,panelBg,paper);
 messages=btn(this,"提醒",0,0,65,40,()=>popup(),panelBg,paper);
 pairButton=btn(this,"一键双开",0,0,96,40,()=>run("pair"),mint,forest);
 fold=btn(this,"收起",0,0,65,40,()=>stash(),panelBg,paper);
 opts=btn(this,"···",0,0,42,40,()=>more.Show(opts,new Point(opts.Width,42),ToolStripDropDownDirection.BelowLeft),panelBg,paper);
 opts.AccessibleName="更多操作与设置";
 tips.SetToolTip(messages,"按账号查看提醒，不会显示消息正文");
 tips.SetToolTip(modeButton,"在双栖中嵌入，或独立显示当前微信");
 tips.SetToolTip(pairButton,"补齐尚未启动的微信窗口");
 foreach(var c in cards)tips.SetToolTip(c,"点击切换微信，右键修改备注");
 tips.SetToolTip(opts,"更多操作与设置");tips.SetToolTip(fold,"收进托盘并隐藏任务栏图标。要保留图标，请点右上角的最小化。");
 more=menu();
 more.Items.Add("独显 / 嵌入",null,(a,b)=>mode());
 more.Items.Add("选择微信程序…",null,(a,b)=>{scan();if(slots.Any(x=>x!=null)){note("更改微信路径前请先退出微信。");return;}if(selectClient()){scan();note("微信路径已更新。");}});
 var keep=new ToolStripMenuItem("保留微信原生托盘图标"){CheckOnClick=true};
 keep.CheckedChanged+=(a,b)=>{leaveIcons=keep.Checked;icons(!leaveIcons);};more.Items.Add(keep);
 more.Items.Add("左右并排",null,(a,b)=>run("split"));more.Items.Add("还原位置",null,(a,b)=>run("reset"));
 more.Items.Add("修复黑边",null,(a,b)=>run("repair"));more.Items.Add("-");
 more.Items.Add("修改主号备注",null,(a,b)=>rename(0));more.Items.Add("修改小号备注",null,(a,b)=>rename(1));
 more.Items.Add("对调两个窗口",null,(a,b)=>run("swap"));
 var keysItem=new ToolStripMenuItem("快捷键   Alt + 1 / 2"){Checked=keys,CheckOnClick=true};
 keysItem.CheckedChanged+=(a,b)=>{keys=keysItem.Checked;refreshKeys();save();};more.Items.Add(keysItem);
 alerts=!services||!File.Exists(root+"mute.flag");
 var enhanced=new ToolStripMenuItem("辅助检测后台窗口变化"){CheckOnClick=true,Checked=!services||!File.Exists(root+"basic.flag")};
 observeLayout=enhanced.Checked;
 enhanced.ToolTipText="在内存里比较微信窗口布局以辅助提醒，不保存图像。关闭后仅使用导航栏红点、标题及系统信号。";
 enhanced.CheckedChanged+=(a,b)=>{observeLayout=enhanced.Checked;layouts.Clear();try{if(observeLayout)File.Delete(root+"basic.flag");else File.WriteAllText(root+"basic.flag","basic");}catch{note("辅助检测设置未保存。");}};
 more.Items.Add(enhanced);
 var alertItem=new ToolStripMenuItem("新消息提醒"){Checked=alerts,CheckOnClick=true};
 alertItem.CheckedChanged+=(a,b)=>{alerts=alertItem.Checked;syncQuiet();if(!alerts){closeBanners();layouts.Clear();notices.Clear();marks.Clear();titles.Clear();lastSignal.Clear();emptySamples.Clear();repaint();}try{if(alerts)File.Delete(root+"mute.flag");else File.WriteAllText(root+"mute.flag","mute");}catch{note("设置未保存。");}};more.Items.Add(alertItem);
 more.Items.Add("退出双栖（保留微信）",null,(a,b)=>run("quit"));
 stage=new Panel{BackColor=forest,Visible=false};Controls.Add(stage);
 empty=new Landing(this){Text="选择一个微信窗口，或用「一键双开」打开两个微信。"};Controls.Add(empty);
 footer=label(this,"右键账号可修改备注   ·   重新登录后请核对主副号",15,832,880,32,12,smoke);
 quietButton=btn(this,"静音 30 分钟",0,0,124,29,toggleQuiet,forest,mint);
 tips.SetToolTip(quietButton,"临时关闭双栖弹窗，保留红点与微信自身提醒");syncQuiet();
 arrange();Move+=(s,e)=>{align();lower();};Resize+=(s,e)=>deckResized();
 if(!services)return;
 var poll=new Timer{Interval=140};int count=0;
 poll.Tick+=(s,e)=>{for(int k=0;k<events.Length;k++)if(events[k].WaitOne(0)){run(commands[k]);if(realExit)return;}
 if(++count%7==0){scan();checkAlerts();}if(count%7==0)pulse();if(count%4==0){probe(0);probe(1);}if(count%2==0)settle();};
 Shown+=(s,e)=>{try{Grouping.Assign(Handle,-1);}catch{}makeTray();refreshKeys();scan();shell=RegisterWindowMessage("SHELLHOOK");RegisterShellHookWindow(Handle);poll.Start();BeginInvoke((Action)(()=>run(start)));};
 FormClosing+=(s,e)=>{if(!realExit&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;stash();return;}
 realExit=true;closeBanners();poll.Stop();++seq;DeregisterShellHookWindow(Handle);icons(false);unpark();releaseOther();detach(false);foreach(var slot in slots)managed(slot,false);
 for(int k=0;k<3;k++)if(registered[k])UnregisterHotKey(Handle,71+k);
 for(int i=0;i<2;i++){var v=get(i);if(v!=null&&hidden.Contains(v.Key))mini(i);}
 if(fly!=null&&!fly.IsDisposed)fly.Close();if(tray!=null){tray.Visible=false;tray.Dispose();}if(red!=null)red.Dispose();};
 }
 [STAThread]static void Main(string[] args){
 SetProcessDPIAware();SetCurrentProcessExplicitAppUserModelID("Local.WeixinDuo.Nest");Application.EnableVisualStyles();string cmd=args.Length==1&&commands.Contains(args[0])?args[0]:"manager";
 events=commands.Select(c=>new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\WeixinDuo2026_"+c)).ToArray();
 using(var gate=new Mutex(false,@"Local\WeixinDuo2026_App")){
 bool acquired=false;try{acquired=gate.WaitOne(0);}catch(AbandonedMutexException){acquired=true;}
 if(!acquired){
 foreach(var p in Process.GetProcessesByName("WeixinDuo"))try{if(p.Id!=Process.GetCurrentProcess().Id&&p.MainModule.FileName==Application.ExecutablePath)AllowSetForegroundWindow(p.Id);}catch{}
 events[Array.IndexOf(commands,cmd)].Set();return;}
 try{if(cmd!="quit")Application.Run(new Duo(cmd));}finally{gate.ReleaseMutex();}}
 }}
static class Grouping{
 [StructLayout(LayoutKind.Sequential)]struct Key{public Guid set;public uint index;}
 [StructLayout(LayoutKind.Explicit,Size=24)]struct Value{[FieldOffset(0)]public ushort type;[FieldOffset(8)]public IntPtr data;}
 [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface Store{void Count(out uint n);void At(uint n,out Key k);void Get(ref Key k,out Value v);void Set(ref Key k,ref Value v);void Commit();}
 [DllImport("shell32.dll")]static extern int SHGetPropertyStoreForWindow(IntPtr h,ref Guid id,[MarshalAs(UnmanagedType.Interface)]out Store store);
 static void put(Store store,uint index,string text){
 var k=new Key{set=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),index=index};
 var v=new Value{type=31,data=Marshal.StringToCoTaskMemUni(text)};
 try{store.Set(ref k,ref v);}finally{Marshal.FreeCoTaskMem(v.data);}}
 public static void Assign(IntPtr h,int n){
 Guid id=typeof(Store).GUID;Store s;Marshal.ThrowExceptionForHR(SHGetPropertyStoreForWindow(h,ref id,out s));
 try{put(s,2,"\""+Application.ExecutablePath+"\" "+(n<0?"manager":n==0?"main":"second"));
 put(s,3,AppDomain.CurrentDomain.BaseDirectory+"Nest.ico,0");put(s,4,"双栖 · 微信工作台");put(s,5,"Local.WeixinDuo.Nest");s.Commit();}
 finally{Marshal.ReleaseComObject(s);}}
}
