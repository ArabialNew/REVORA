using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Revora {
    public sealed partial class M6View {
        // Standalone, opt-in measurement: real presentation, uncapped, no preference changes.
        IEnumerator Measure(){
            Application.runInBackground=true;
            Screen.SetResolution(1920,1080,FullScreenMode.FullScreenWindow);
            AudioListener.volume=0;
            yield return new WaitForSecondsRealtime(.9f);
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath,"../MenuBench.png"));
            yield return null;
            Map=1;Spawn=0;
            Traffic.Set(3);
            SetPreset(5,false);
            blur=3;particles=2;DialBlur=true;
            Prefs.Weather=2;Prefs.Sunset=0;Atmosphere();
            m6.Manual=false;
            m6.Wipers=true;
            var body=m6.GetComponent<Rigidbody>();
            foreach(int segment in new[]{1,2,3}){
                Map=segment==3?0:1;
                int mode=segment==3?2:segment;
                View(mode);
                Begin();
                while(Loading)yield return null;
                yield return new WaitForSeconds(.75f);
                body.linearVelocity=body.rotation*Vector3.forward*22;
                yield return new WaitForSeconds(1.2f);
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(Application.dataPath,$"../ViewBench{segment}.png"));
                yield return new WaitForSeconds(.65f);
                var frames=new double[12000];
                int n=0,mirrorFrames=0,roadFrames=0,slow=0,streamFrames=0,lensStart=lens.Frames;
                float minSpeed=float.PositiveInfinity,maxSpeed=0,maxHeight=0,maxImpact=0;
                int contacts=Traffic.Impacts;
                var wetCamera=Map==1?m6.City.Reflection.Camera:pass.Reflection.Camera;
                double streamMax=0;
                bool streaming=false;
                // Retain a small trace without allocating or writing to the log
                // on a slow frame. Separate the inter-frame gap from camera work.
                var stalls=new (int frame,float z,double gap,double cameras,bool stream,bool gc)[8];
                int collections=GC.CollectionCount(0);
                double start=Time.realtimeSinceStartupAsDouble,previous=start;
                double renderStart=start;
                float begin=m6.transform.position.z;
                void BeginCamera(ScriptableRenderContext context,Camera camera){
                    if(camera==wetCamera)renderStart=Time.realtimeSinceStartupAsDouble;
                }
                void Frame(ScriptableRenderContext context,Camera camera){
                    if(camera==wetCamera){roadFrames++;return;}
                    if(camera!=eye){mirrorFrames++;return;}
                    if(n>=frames.Length)return;
                    double now=Time.realtimeSinceStartupAsDouble;
                    double ms=frames[n++]=(now-previous)*1000;
                    var position=body.position;
                    float surface=m6.City?Expressway.Height(position.z):ForestPass.Surface(position.x,position.z);
                    maxHeight=Mathf.Max(maxHeight,Mathf.Abs(position.y-surface));
                    maxImpact=Mathf.Max(maxImpact,m6.Impact);
                    minSpeed=Mathf.Min(minSpeed,m6.Kmh);maxSpeed=Mathf.Max(maxSpeed,m6.Kmh);
                    bool loading=m6.City?m6.City.Streaming:pass.Streaming;
                    int currentGC=GC.CollectionCount(0);
                    if(ms>1000.0/45){
                        if(slow<stalls.Length)stalls[slow]=(n,position.z,(renderStart-previous)*1000,
                            (now-renderStart)*1000,streaming || loading,currentGC!=collections);
                        slow++;
                    }
                    collections=currentGC;
                    if(streaming || loading){
                        streamFrames++;
                        streamMax=Math.Max(streamMax,ms);
                    }
                    streaming=loading;
                    previous=now;
                }
                RenderPipelineManager.beginCameraRendering+=BeginCamera;
                RenderPipelineManager.endCameraRendering+=Frame;
                while(n<frames.Length && Time.realtimeSinceStartupAsDouble-start<(Map==1?18:12))yield return null;
                RenderPipelineManager.beginCameraRendering-=BeginCamera;
                RenderPipelineManager.endCameraRendering-=Frame;
                if(n==0){Debug.LogError("BAYBENCH no render callbacks");Application.Quit(1);yield break;}
                double window=0,minRate=double.PositiveInfinity;
                for(int l=0,r=0;r<n;r++){
                    window+=frames[r];
                    while(window-frames[l]>=1000)window-=frames[l++];
                    if(window>=1000)minRate=Math.Min(minRate,(r-l+1)*1000/window);
                }
                Array.Sort(frames,0,n);
                for(int i=0;i<Math.Min(slow,stalls.Length);i++){
                    var s=stalls[i];
                    Debug.Log(FormattableString.Invariant($"BAYSLOW {segment} frame {s.frame} z {s.z:F1} m, gap {s.gap:F2} ms, cameras {s.cameras:F2} ms, stream {s.stream}, collection {s.gc}"));
                }
                Debug.Log(FormattableString.Invariant($"BAYDRIVE {segment} speed {minSpeed:F1}-{maxSpeed:F1} km/h, road offset {maxHeight:F2} m, impact {maxImpact:F2}, traffic contacts {Traffic.Impacts-contacts}"));
                Debug.Log(FormattableString.Invariant($"BAYSTREAM {segment} active frames {streamFrames}, worst {streamMax:F2} ms, frames >22.22 ms (whole drive): {slow}/{n}"));
                Debug.Log(FormattableString.Invariant($"BAYBENCH {Screen.width}x{Screen.height} scale {pipeline.renderScale:F2} quality {preset} map {Map} camera {mode} cars {Traffic.Count} distance {m6.transform.position.z-begin:F0} frames {n} mirrors {mirrorFrames} wet {roadFrames} lens {lens.Frames-lensStart} avg {n/(previous-start):F1} FPS min1s {minRate:F1} FPS p95 {frames[(int)(n*.95)]:F2} ms p99 {frames[(int)(n*.99)]:F2} ms worst {frames[n-1]:F2} ms GPU {SystemInfo.graphicsDeviceName}"));
                Cluster.TogglePause();
            }
            Application.Quit();
        }
    }
}
