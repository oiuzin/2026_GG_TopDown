using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.EventSystems;
public sealed partial class ReportStageOne {
 RectTransform pauseMenu;
 bool Paused(){
  if(Keyboard.current!=null&&Keyboard.current.escapeKey.wasPressedThisFrame){
   if(!pauseMenu){
    pauseMenu=ReportUI.Image(hud.parent,"Pause",0,0,1,1,new Color32(3,11,17,232)).rectTransform;
    pauseMenu.GetComponent<Image>().raycastTarget=true;
    ReportUI.Label(pauseMenu,"일시정지",.2f,.66f,.8f,.8f,59,Signal);
    ReportUI.Label(pauseMenu,"이동  WASD / 방향키     조사  E     선택  1 / 2",.08f,.54f,.92f,.64f,29,Paper);
    ReportUI.Button(pauseMenu,"계속하기",.36f,.405f,.64f,.49f,Signal,Ink,Unpause);
    ReportUI.Button(pauseMenu,"타이틀로",.36f,.30f,.64f,.385f,Ink,Paper,()=>{Unpause();SceneManager.LoadScene("ReportTitle");});
    pauseMenu.gameObject.SetActive(false);
   }
   if(pauseMenu.gameObject.activeSelf){Unpause();return true;}
   Time.timeScale=0;pauseMenu.gameObject.SetActive(true);pauseMenu.GetComponentInChildren<Button>().Select();
  }
  return pauseMenu&&pauseMenu.gameObject.activeSelf;
 }
 void Unpause(){Time.timeScale=1;pauseMenu.gameObject.SetActive(false);EventSystem.current.SetSelectedGameObject(null);}
}
