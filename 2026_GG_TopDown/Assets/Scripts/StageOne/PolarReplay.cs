using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using System.Collections.Generic;
using System.IO;
using System.Collections;
using System.Linq;

public class PolarReplay:MonoBehaviour {
 public static int frame;
 static bool record=PolarFilm.Flag("-film");
 IEnumerator Start(){
  Application.runInBackground=true; if(record){Time.captureFramerate=20;StartCoroutine(Capture());}
  else Time.timeScale=1;
  if(SceneManager.GetActiveScene().name=="ReportTitle"){
   yield return new WaitForSeconds(2*PolarFilm.Pace);
   var play=Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b=>b.name.Contains("새 게임"));
   play.onClick.Invoke();
  }
 }
 RenderTexture captureRT; void OnDestroy(){if(captureRT)Destroy(captureRT);}
 IEnumerator Capture(){
  string path=Path.Combine(Application.dataPath,"../../../../work/gg/stills");
  path=Path.GetFullPath(path);Directory.CreateDirectory(path);
  var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);
  yield return null; var cam=Camera.main??Object.FindFirstObjectByType<Camera>();
  if(!cam)cam=gameObject.AddComponent<Camera>();
  var rt=new RenderTexture(1280,720,24);captureRT=rt;rt.Create();cam.targetTexture=rt;
  foreach(var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)){
   if(!c.enabled||!c.isRootCanvas||c.renderMode!=RenderMode.ScreenSpaceOverlay)continue;
   c.renderMode=RenderMode.ScreenSpaceCamera;c.worldCamera=cam;c.sortingOrder=31000;c.planeDistance=cam.nearClipPlane+.25f;
  }
  while(true){
   yield return new WaitForEndOfFrame();
   Canvas.ForceUpdateCanvases(); cam.Render();var prev=RenderTexture.active;RenderTexture.active=rt;tex.ReadPixels(new Rect(0,0,1280,720),0,0,false);RenderTexture.active=prev;tex.Apply();
   File.WriteAllBytes(Path.Combine(path,frame.ToString("D5")+".jpg"),tex.EncodeToJPG(92));
   if(frame%20==0)Debug.Log("FRAME "+frame);
   frame++;
  }
 }
}
public sealed partial class ReportStageOne {
 string Goal(){
  if(scenario==1){
   if(phase==Phase.Verify)return !evidence.Contains("생활 기록")?"생활 기록":"인원 단말";
   if(phase==Phase.Blackout)return "전력 제어반";
   if(phase==Phase.Chase)return "본관동 전체 봉쇄";
   if(phase==Phase.Evacuate)return "비상 해치로 나가기";
  }
  if(scenario==2)return !power.Contains("점검")?"발전기":!power.Contains("손전등")?"손전등":!power.Contains("부품")?"퓨즈와 교체 모듈":!power.Contains("감시")?"감시실 CCTV":!power.Contains("배전")?"비상 배전반":!power.Contains("발전기")?"발전기 부품 장착":!power.Contains("복구")?"전력 제어 단말":!power.Contains("기록")?"연구동 출입 기록":"연구동으로 이동";
  if(scenario==4)return research.Contains("최종 기록")?"야외로 나가기":!research.Contains("기록001")?"기록 001":!research.Contains("CCTV")?"과거 CCTV":!research.Contains("카드")?"카드키":"B1로 내려가기";
  if(scenario==5)return !research.Contains("기록002")?"기록 002":!research.Contains("기록003")?"기록 003":!research.Contains("최종 기록")?"최종 식별 기록":"1F로 올라가기";
  return null;
 }
 struct Node {public Vector2Int previous;public Spot door;}
 readonly Dictionary<Vector2Int,Node> route=new();
 readonly Queue<Vector2Int> open=new();
 readonly List<Vector2> walk=new();
 Spot use;
 string lastGoal;float delay,stuck;
 Vector2Int lastPos;
 Vector2 where;
 Text guide;
 Image still;
 void Route(Vector2 here,string goal){
  route.Clear();open.Clear();walk.Clear();use=null;
  var start=MainBuildingPlan.Cell(here);
  var target=spots.Find(x=>x.Name==goal);
  if(target==null&&(!storageKey||goal!="카드키"))return;
  Vector2 dest=target==null?(Vector2)storageKey.transform.position:target.Position;
  open.Enqueue(start);route[start]=new Node{previous=start};
  while(open.Count>0){
   var current=open.Dequeue();
   var pos=MainBuildingPlan.World(current);
   if((pos-dest).sqrMagnitude<(target==null?.44f:2.2f)&&(target==null||ClearPath(pos,dest))){
    use=target;where=dest;
    while(current!=start){
     var hop=route[current];
     if(hop.door!=null){use=hop.door;walk.Clear();where=use.Position;}
     else walk.Add(MainBuildingPlan.World(current));
     current=hop.previous;
    }
    walk.Reverse();return;
   }
   foreach(var dir in Directions){
    var next=current+dir;
    if(route.ContainsKey(next)||!Passable(player,pos,MainBuildingPlan.World(next)))continue;
    route[next]=new Node{previous=current};open.Enqueue(next);
   }
   for(int j=0;j<passages.Length;j++){
    var d=passages[j];if(!string.IsNullOrEmpty(d.scene)||route.ContainsKey(d.destination)||(d.point-current).sqrMagnitude>2)continue;
    if(!spots[j].Available()||!ClearPath(pos,spots[j].Position))continue;
    route[d.destination]=new Node{previous=current,door=spots[j]};open.Enqueue(d.destination);
   }
  }
  if(PolarFilm.Demo)Debug.LogWarning("NO PATH "+goal+" "+start+" to "+dest+" visited "+route.Count);
 }
 void Pilot(ref Vector2 move,ref bool interact){
  if(whiteoutRun){if(PolarFilm.Demo)move=searching?Vector2.zero:Vector2.up;guide.text="";return;}
  string goal=Goal();if(goal==null)return;
  Vector2 pos=player.transform.position;var cell=MainBuildingPlan.Cell(pos);
  if(goal!=lastGoal||(!PolarFilm.Demo&&cell!=lastPos)||Vector2.Distance(cell,lastPos)>6){
   Route(pos,goal);lastGoal=goal;lastPos=cell;delay=.13f;
   if(PolarFilm.Demo)Debug.Log($"PATH {goal} at {cell} via {use?.Name} {walk.Count}");
  }
  lastPos=cell;
  while(walk.Count>0&&Vector2.Distance(pos,walk[0])<.06f)walk.RemoveAt(0);
  Vector2 delta=(walk.Count==0?where:walk[0])-pos;
  string bearing=Mathf.Abs(delta.x)>Mathf.Abs(delta.y)?(delta.x>0?"동":"서"):(delta.y>0?"북":"남");
  var name=use==null?goal:use.Name;
  guide.text=(walk.Count>0?bearing+"쪽   /   ":"E   /   ")+name;
  if(!PolarFilm.Demo)return;
  if(Time.frameCount%180==0)Debug.Log($"PILOT {goal} {pos} {delta} {walk.Count}"); delay-=Time.deltaTime;
  if(delay>0)return;
  if(walk.Count>0){
   move=Vector2.ClampMagnitude(delta/((phase==Phase.Chase?5.65f:5.25f)*Mathf.Max(.001f,Mathf.Min(.035f,Time.deltaTime))),1);
   return;
  }
  if(use==null){move=delta.normalized;return;}
  FindSpot(pos);
  if(nearest==use){interact=true;lastGoal=null;stuck=0;return;}
  move=delta.normalized;stuck+=Time.deltaTime;
  if(stuck>1){Debug.LogWarning($"BLOCKED {use.Name} near {nearest?.Name} {pos}");stuck=0;}
 }
 float nextAt;
 void AdvanceDemo(){
  if(Time.time<nextAt)return;
  if(choosing){Choose(scenario!=3||!PolarFilm.Stay);nextAt=Time.time+.5f;return;}
  if(dialogue!=null){NextLine();nextAt=Time.time+1.55f*PolarFilm.Pace;}
 }
 void DisplayStill(int id){
  still.gameObject.SetActive(id>=0);
  if(id>=0){still.sprite=PolarFilm.Plate(id);still.preserveAspect=true;}
 }
}






