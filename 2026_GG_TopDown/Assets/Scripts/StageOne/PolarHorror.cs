using UnityEngine;
using UnityEngine.UI;
using System.Collections;
using System.Collections.Generic;
public sealed partial class ReportStageOne {
 readonly Dictionary<SpriteRenderer,float> stride=new();
 float walked;
 void Footstep(Vector2 motion){
  walked+=motion.magnitude;
  if(walked<.76f)return;
  walked%=.76f; PlayEffect("Film/Step");
 }
 void FadeMusic(bool mute){
  if(PolarFilm.Music)PolarFilm.Music.mute=mute;
  if(PolarFilm.Demo)Debug.Log("DUCK "+PolarReplay.frame+" "+(mute?0:1));
 }
 IEnumerator Shock(bool camera){
  cutscene=true;
  FadeMusic(true);
  var rt=still.rectTransform;var pos=rt.anchoredPosition;
  if(camera){CameraStill("Four");}
  else DisplayStill(4);
  PlayEffect("Film/Radio");yield return new WaitForSeconds(.65f);
  DisplayStill(5);
  if(camera)still.sprite=ReportUI.Asset("Film/Lens");
  PlayEffect("Film/Impact");
  yield return new WaitForSeconds(.13f);
  DisplayStill(-1);
  blackout.color=Color.black;
  yield return new WaitForSeconds(camera?.98f:.73f);
  PlayEffect("Film/Rush");DisplayStill(5);
  if(camera)still.sprite=ReportUI.Asset("Film/Lens");
  PlayEffect("Film/Sting");
  for(float t=0;t<.46f;t+=Time.deltaTime){
   rt.localScale=Vector3.one*(1.02f+(camera?.55f:.73f)*(1f-Mathf.Exp(-14f*t)));
   rt.anchoredPosition=pos+new Vector2(Mathf.Sin(t*91)*14,camera?0:Mathf.Cos(81*t)*9);
   yield return null;
  }
  rt.localScale=Vector3.one;rt.anchoredPosition=pos;DisplayStill(-1);FadeMusic(false);
  if(camera)yield return StartCoroutine(DoorSignal());
 }
 void Evidence(string who,string lineText){
  string img=null;
  if(lineText.Contains("네 사람 모두"))img="Fallen";
  if(img!=null){still.gameObject.SetActive(true);still.preserveAspect=true;still.sprite=ReportUI.Asset("Film/"+img);}
  string prop=who switch{
   
   "본부" or "무전기"=>"Comms","기록 001" or "기록 002" or "기록 003" or "최종 기록"=>"Notes",
   "출입 기록"=>"Pass",_=>null};
  if(lineText.Contains("등록 인원 5"))prop="Pass";
  if(lineText.Contains("정리되어 있네요"))prop="Notes";
  if(lineText.Contains("손전등을 챙"))prop="Lamp";
  if(lineText.Contains("열쇠를 찾았"))prop="Key";
  if(lineText.Contains("카드키 획득"))prop="Pass";
  if(lineText.Contains("응급처치 키트"))prop="Aid";
  if(lineText.Contains("교체 부품 장착")||lineText.Contains("퓨즈를"))prop="Module";
  if(lineText.Contains("전력 제어반 부분")||lineText.Contains("비상 전력 연결"))prop="Panel";
  if(prop==null)return;
  if(prop=="Key"||prop=="Lamp"||prop=="Module"||prop=="Aid"||prop=="Pass")PlayEffect("Film/Take");
  document.sprite=ReportUI.Asset("Film/"+prop);document.enabled=true;document.preserveAspect=true;
  message.rectTransform.anchorMax=new Vector2(.76f,.67f);
 }
 void Traces(int i,SpriteRenderer body){
  body.transform.position+=new Vector3(i%2==0?-.28f:.31f,i%2==0?.39f:-.34f,0);
  for(int k=0;k<4;k++){
   var spot=new GameObject("혈흔").AddComponent<SpriteRenderer>();
   spot.transform.SetParent(body.transform,false);spot.sprite=ReportUI.Asset("Film/Stain",35);
   spot.transform.localPosition=new Vector3(.21f*Mathf.Sin(k*7+i),.31f*k-.18f,0);
   spot.transform.localRotation=Quaternion.Euler(0,0,41*k+23*i);spot.sortingOrder=3;
  }
  body.gameObject.SetActive(false);
 }
}
