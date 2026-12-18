using UnityEngine;
public class PolarMeter:MonoBehaviour {
 float peak;int count;
 void Update(){
   if(++count%20!=0)return;
   float[] samples=new float[512];
   AudioListener.GetOutputData(samples,0);
   foreach(var v in samples)peak=Mathf.Max(peak,Mathf.Abs(v));
 }
 void OnDestroy(){Debug.Log("AUDIO PEAK "+peak+" volume="+AudioListener.volume);}
}
