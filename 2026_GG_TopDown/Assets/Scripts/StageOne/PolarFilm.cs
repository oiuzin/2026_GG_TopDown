using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;

public class PolarFilm:MonoBehaviour {
 public static AudioSource Music;
 public static bool Flag(string x)=>System.Array.IndexOf(System.Environment.GetCommandLineArgs(),x)>=0;
 public static readonly bool Demo=Flag("-polarDemo"), Stay=Flag("-stay");
 public static readonly float Pace=Flag("-fastTest")?.16f:1;
 public static Sprite Plate(int id){
  if(id==0||id==2||id==3)return ReportUI.Asset("Film/"+(id==0?"Outpost":id==2?"Rescue":"Remain"));
  var t=Resources.Load<Texture2D>("AnomalyReport/Film/"+(id>=4?"Alarm":"Plates"));
  if(!t)return null;
  int w=t.width/2,h=t.height/2;
  return Sprite.Create(t,new Rect((id%2)*w+2,(1-id/2%2)*h+2,w-4,h-4),new Vector2(.5f,.5f));
 }
 [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
 static void Launch(){ Application.targetFrameRate=60;SceneManager.sceneLoaded+=OnLevel; }
 static void OnLevel(Scene scene,LoadSceneMode mode){
  Debug.Log("POLAR SCENE "+scene.name+" "+PolarReplay.frame);
  var go=new GameObject("Polar broadcast");
  var music=Music=go.AddComponent<AudioSource>();
  music.clip=Resources.Load<AudioClip>("AnomalyReport/Film/Drift");
  music.volume=.72f;music.loop=true;music.Play();
  if(Demo){go.AddComponent<PolarReplay>();go.AddComponent<PolarMeter>();}
  int id=scene.name=="ReportPrologue"?0:scene.name=="EndingA"?2:scene.name=="EndingB"?3:-1;
  if(id<0)return;
  var old=Object.FindFirstObjectByType<Cutscene>();
  if(old)old.enabled=false;
  foreach(var canvas in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))canvas.enabled=false;
  go.AddComponent<PolarFilm>().Setup(id);
 }
 int reel,idx;
 Text voice,body,number;
 Image plate;
 string[] script;
 float elapsed;
 void Setup(int id){
  reel=id;Time.timeScale=1;
  var root=new ReportUI(transform,Resources.Load<Font>("AnomalyReport/Film/Type")).Root;
  var paper=new Color32(234,243,243,255);var cyan=new Color32(134,223,223,255);
  var ink=new Color32(4,12,20,242);
  ReportUI.Image(root,"Matte",0,0,1,1,Color.black);
  plate=ReportUI.Image(root,"Film",0,0,1,1,Color.white,Plate(id));
  var tab=ReportUI.Image(root,"Slate",.042f,.87f,.36f,.937f,ink);
  ReportUI.Image(tab.transform,"Record",0,0,.011f,1,new Color32(224,67,57,255));
  ReportUI.Label(tab.transform,id==0?"기지 기록   /   영하 50도":id==2?"결말 A   /   귀환":"결말 B   /   잔류",.05f,0,.98f,1,30,paper,TextAnchor.MiddleLeft);
  var bar=ReportUI.Image(root,"Subtitle",.042f,.055f,.958f,.263f,ink);
  ReportUI.Image(bar.transform,"Rule",0,.989f,1,1,cyan);
  voice=ReportUI.Label(bar.transform,"",.034f,.585f,.65f,.9f,33,cyan,TextAnchor.MiddleLeft);
  body=ReportUI.Label(bar.transform,"",.034f,.12f,.94f,.58f,36,paper,TextAnchor.MiddleLeft);
  number=ReportUI.Label(bar.transform,"",.64f,.59f,.97f,.9f,24,cyan,TextAnchor.MiddleRight);
  script=id==0?new[]{"기지 비상 지침|교대 전에는 현장 인원과 본부 명부를 대조할 것.","기지 비상 지침|인원이 일치하지 않을 때는 출입을 통제하고 본부에 보고할 것.","본부|구조선 도착까지 사흘. 기지의 전력 공급을 유지하십시오.","R|눈보라가 시작된 뒤로, 우리는 매일 아침 식당에서 인원을 확인했다.","R|늘 같은 여섯 명이었다."}:id==2?new[]{"구조대|현장 생존자 확인. 혼자입니까?","R|…네. 지금은요.","구조대|탑승하십시오. 신원 확인은 이동 중 진행합니다.","구조대|현장 명부에 일치하는 기록이 없습니다. 이름을 다시 말씀해 주시겠습니까?","R|R입니다. 탐사대원 R.","기지 주파수   /   R|여기는 현장 기지. 발전 설비가 손상됐습니다. 구조를 요청합니다.","기지 주파수   /   R|현재 생존 인원은 여섯 명입니다. 전원 생존. 이상 없습니다."}:new[]{"R|무전기를 껐다. 눈 위에 남은 발자국을 따라 기지로 돌아갔다.","수색 종료 보고|R, E, D, A, C, T. 전원 실종.","다음 겨울   /   후속 탐사대|선발대는 대체 뭘 했길래 전부 연락이 끊긴 거야?","대원 2|발전기도 망가졌다며. 그걸 우리보고 고치라고?","대원 3|괜히 들어갔다가 우리까지 실종되는 거 아냐?","R|일단 들어가서 확인해야지.","대원 1|넌 참 태평하다. 이런 데 와서도.","R|그럼 여기까지 와서 돌아갈 거야?","대원 2|됐어. 빨리 끝내고 나가자.","본부|후속 탐사대 현장 도착을 확인했습니다. 현재 인원을 보고하십시오.","대원 1|여기는 후속 탐사대. 현재 인원 여섯 명 전원 이상 없습니다.","본부|……여섯 명이라고 하셨습니까?","대원 1|네. 여섯 명입니다.","본부|다시 확인하십시오. 귀 탐사대는 다섯 명으로 편성되어 있습니다."};
  Show();
 }
 void Show(){
  var line=script[idx].Split('|');voice.text=line[0];body.text=line[1];
  number.text=$"{idx+1:00} / {script.Length:00}      E  다음";
  plate.color=reel==3&&idx==1?Color.black:Color.white;
  if(reel==3&&idx==0)plate.sprite=Plate(0);
  if(reel==3&&idx==2)plate.sprite=Plate(3);
  if((reel==2&&idx==5)||(reel==3&&idx==9)){
   if(Demo)Debug.Log("SOUND "+PolarReplay.frame+" Film/Radio");
   GetComponent<AudioSource>().PlayOneShot(Resources.Load<AudioClip>("AnomalyReport/Film/Radio"),.55f);
   if(reel==2){plate.rectTransform.localScale=Vector3.one*1.75f;plate.rectTransform.anchoredPosition=new Vector2(-500,290);}
  }
 }
 System.Collections.IEnumerator EndTransmission(){
  Music.Stop();plate.transform.SetAsLastSibling();plate.rectTransform.localScale=Vector3.one;plate.rectTransform.anchoredPosition=Vector2.zero;
  if(Demo)Debug.Log("DUCK "+PolarReplay.frame+" 0");
  yield return new WaitForSeconds(1.65f);
  ReportUI.Label(plate.transform,"이상 보고서",.1f,.48f,.9f,.62f,63,new Color32(226,235,236,255));
  ReportUI.Label(plate.transform,reel==2?"01    /    귀환":"02    /    잔류",.1f,.36f,.9f,.47f,30,new Color32(132,203,203,255));
  yield return new WaitForSeconds(3f);
  ReportStageOne.ResetRun();
  if(Demo){Debug.Log("POLAR FINISHED");Application.Quit();yield break;}
  SceneManager.LoadScene("ReportTitle");
 }
 void Update(){
  elapsed+=Time.deltaTime;var k=Keyboard.current;
  bool key=k!=null&&(k.eKey.wasPressedThisFrame||k.spaceKey.wasPressedThisFrame||k.enterKey.wasPressedThisFrame);
  if(elapsed<.12f||!(key||(Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame)||Demo&&elapsed>Mathf.Max(2.3f,body.text.Length*.092f)*Pace))return;
  elapsed=0;
  if(++idx<script.Length){Show();return;}
  enabled=false;plate.color=Color.black;body.text=voice.text=number.text="";
  if(reel!=0){StartCoroutine(EndTransmission());return;}
  if(Demo&&reel!=0){Debug.Log("POLAR FINISHED");Application.Quit();return;}
  SceneManager.LoadScene(reel==0?"StageOne":"ReportTitle");
 }
}
