using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
public sealed partial class ReportStageOne {
 RectTransform logbook,feed;
 bool NotesOpen(){
  var kb=Keyboard.current;
  if(kb==null||dialogue!=null||choosing||cutscene||phase==Phase.Finished||pauseMenu&&pauseMenu.gameObject.activeSelf)return false;
  if(logbook){
   if(kb.tabKey.wasPressedThisFrame||kb.escapeKey.wasPressedThisFrame){Destroy(logbook.gameObject);Time.timeScale=1;}
   return true;
  }
  if(!kb.tabKey.wasPressedThisFrame)return false;
  Time.timeScale=0;
  logbook=ReportUI.Image(hud.parent,"Log",0,0,1,1,new Color32(5,13,20,249)).rectTransform;
  ReportUI.Label(logbook,"현장 수첩     /     R",.08f,.82f,.64f,.94f,45,Signal,TextAnchor.MiddleLeft);
  ReportUI.Label(logbook,"TAB    닫기",.72f,.82f,.92f,.94f,26,Paper,TextAnchor.MiddleRight);
  int count=0;
  void Row(string pic,string name,string note,bool found){
   float y=.68f-.132f*count++;
   var row=ReportUI.Image(logbook,"Entry",.08f,y,.92f,y+.115f,new Color32(18,35,47,255)).transform;
   if(found)ReportUI.Image(row,"Item",.014f,.07f,.091f,.93f,Color.white,ReportUI.Asset("Film/"+pic)).preserveAspect=true;
   ReportUI.Label(row,found?name:"미확인",.11f,.1f,.34f,.9f,30,found?Signal:Color.gray,TextAnchor.MiddleLeft);
   ReportUI.Label(row,found?note:"아직 확인한 기록이 없다.",.35f,.1f,.99f,.9f,27,found?Paper:Color.gray,TextAnchor.MiddleLeft);
  }
  if(scenario<=1){
   Row("Comms","본부 무전","현장 여섯 명. 본부의 등록 인원은 다섯 명.",true);
   Row("Notes","생활 기록","E와 나란히 서명했다. 문은 두 번, 쉬었다 한 번.",evidence.Contains("생활 기록"));
   Row("Pass","등록 명단","R · D · A · C · T.  E의 이름만 빠졌다.",evidence.Contains("인원 단말"));
   Row("Key","관제실 열쇠","관제실에서 본관동의 비상 셔터를 내릴 수 있다.",inventory.keys>0);
   Row("Aid","응급처치","응급처치함을 열고 상처를 치료했다.",evidence.Contains("응급처치"));
  }else if(scenario==2){
   Row("Lamp","손전등","시선을 고정하면 동료들의 변화가 멈춘다.",power.Contains("손전등"));
   Row("Module","교체 퓨즈",power.Contains("발전기")?"발전기에 장착했다.":"주 발전기의 끊어진 회로를 잇는 부품.",power.Contains("부품"));
   Row("Monitor","감시실","두 카메라에 동시에 A가 보인다. 문밖에는 네 명.",power.Contains("감시"));
   Row("Panel","전력망",power.Contains("복구")?"내부 네트워크에 연결했다.":"비상 회로 연결. 주 발전기 복구가 필요하다.",power.Contains("배전"));
   Row("Pass","연구동 출입","내 이름이 남아 있다. 들어간 기억은 없다.",power.Contains("기록"));
  }else{
   Row("Notes","기록 001","모두 추가 인원과 오래 일했다고 기억한다.",research.Contains("기록001"));
   Row("Monitor","과거 CCTV","나와 E가 나란히 지하로 향한다.",research.Contains("CCTV"));
   Row("Pass","지하 출입증","제한 구역 B1 출입 허가.",research.Contains("카드"));
   Row("Notes","기록 002 · 003",research.Contains("기록003")?"신체와 기억 검사로도 구별할 수 없다.":"개체는 말투와 기억까지 흉내 낸다.",research.Contains("기록002"));
   Row("Comms","최종 식별","R · E · D · A · C · T 모두 식별 불가.",research.Contains("최종 기록"));
  }
  return true;
 }

 void CameraStill(string source){
  still.gameObject.SetActive(true);
  still.sprite=ReportUI.Asset("Film/"+source);still.preserveAspect=true;
 }
 System.Collections.IEnumerator ArchiveBreak(){
  cutscene=true; FadeMusic(true);blackout.color=Color.black;
  yield return new WaitForSeconds(.45f);
  PlayEffect("Film/Sting");
  var face=ReportUI.Image(still.transform.parent,"Echo",0,0,1,1,new Color32(120,213,166,255),portraits["R"]);
  face.rectTransform.localScale=Vector3.one*1.35f;face.preserveAspect=true;
  yield return new WaitForSeconds(.39f);
  Destroy(face.gameObject);blackout.color=Color.clear;
  FadeMusic(false);cutscene=false;
  Speak(null,"시스템|녹화 파일을 재생할 수 없습니다.");
 }
 System.Collections.IEnumerator DoorSignal(){
  cutscene=true;PlayEffect("Film/Knock");yield return new WaitForSeconds(.31f);
  PlayEffect("Film/Knock");yield return new WaitForSeconds(.65f);
  Speak(()=>StartCoroutine(BlackoutSignal()),"A|R님, 안에 계세요?","A|문 좀 열어 주세요.");
 }
 System.Collections.IEnumerator BlackoutSignal(){
  PlayEffect("shutter");blackout.color=Color.black;yield return new WaitForSeconds(.84f);
  blackout.color=Color.clear;cutscene=false;Speak(null,"시스템|정전. 비상 전력을 복구하십시오.");
 }
}
