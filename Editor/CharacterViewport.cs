using L = EasyCharacterAnimation.WorkshopLocalization;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using Object=UnityEngine.Object;

namespace EasyCharacterAnimation
{
    public sealed class CharacterViewport : VisualElement,IDisposable
    {
        public Func<GameObject> Source;
        public Func<Vector3?> OriginOverride;
        public Func<Transform[]> Bones;
        public Func<Transform> Selected;
        public Func<bool> ShowBones;
        public Func<bool> CanEdit;
        public Func<bool> MoveTool;
        public Func<bool> TranslationHandles;
        public Func<Quaternion> HandleFrame;
        public Func<Vector3> HandlePivot;
        public Func<bool> PreferControls,PointPlacement;
        public Action<Ray> PlacePoint;
        public Func<IEnumerable<Vector3>> ExtraPoints;
        public Func<IEnumerable<(Vector3,Vector3)>> ExtraSegments;
        public Func<WeightPaintSession> Weights;
        public Action<Transform> Picked,BeginEdit,EndEdit;
        public Func<Transform,bool,bool> SelectWithModifiers;
        public Func<Transform> ActiveDragSurface;
        public Func<Transform,bool> IsSelected;
        public Action<Transform,Vector3,Quaternion> Edit;
        public Action<string> Error;
        public Action RequestRepaint;
        public int RenderCount { get; private set; }
        public int BakeCount { get; private set; }
        public RenderTexture Texture=>texture;
        public Camera PreviewCamera=>camera;
        public bool HasResources=>scene.IsValid();
        readonly Image image;
        readonly Label selectionLabel;
        readonly Label performanceLabel;
        double fpsSampleTime;
        int fpsSampleFrames;
        readonly IVisualElementScheduledItem ticker;
        Scene scene;
        Camera camera;
        RenderTexture texture;
        RenderTexture fullTexture,motionTexture;
        Vector2 viewportSize;
        bool fastNavigation=true;
        Material overlayMaterial,weightMaterial;
        Mesh lines,points;
        MeshRenderer lineRenderer,pointRenderer;
        GameObject source;
        Vector3 WorldOrigin=>OriginOverride?.Invoke()??source.transform.position;
        readonly List<Proxy> proxies=new List<Proxy>();
        readonly List<Marker> markers=new List<Marker>();
        readonly List<Renderer> rendererCache=new List<Renderer>();
        readonly List<AttachmentSocket> socketCache=new List<AttachmentSocket>();
        readonly List<WeaponGrip> gripCache=new List<WeaponGrip>();
        readonly List<PoseHandle> controlCache=new List<PoseHandle>();
        readonly HashSet<Transform> boneMarkers=new HashSet<Transform>();
        readonly List<int> lineIndices=new List<int>();
        double nextStructureCheck,lastCameraTime;
        Transform captionTarget;
        bool captionInitialized,cameraSettling,cameraInitialized;
        Vector3 displayedPivot;
        Quaternion displayedRotation;
        float displayedDistance;
        bool disposed,showAttachments=true,selectObjects,frameRequested=true;
        Vector3 pivot;
        float yaw=0,pitch=5,distance=3,radius=1;
        int axis;
        int ringAxis, translationAxis;
        Vector3 dragAxis,dragPivot,dragVector;
        Vector2 dragAxisPixelsPerUnit;
        bool dragPlaneValid;
        bool dragging,painting,editStarted;
        int button,pointerId;
        Vector2 lastPointer;
        Transform editTarget;
        Transform pendingSelectionToggle;
        double nextRender;
        double navigationTime,lastRender;
        int visualHash=int.MinValue,maxResolution=2048;
        readonly HashSet<KeyCode> navigationKeys=new HashSet<KeyCode>();
        readonly List<Vector3> lineVertices=new List<Vector3>();
        readonly List<Color> lineColors=new List<Color>();
        readonly List<Vector3> pointVertices=new List<Vector3>();
        readonly List<Color> pointColors=new List<Color>();
        readonly List<int> pointIndices=new List<int>();
        static readonly Vector3[] Octa={Vector3.right,Vector3.left,Vector3.up,Vector3.down,Vector3.forward,Vector3.back};
        static readonly int[] OctaTriangles={0,2,4,2,1,4,1,3,4,3,0,4,2,0,5,1,2,5,3,1,5,0,3,5};
        sealed class Proxy
        {
            public Renderer source;
            public MeshFilter filter;
            public MeshRenderer renderer;
            public Mesh baked;
            public Transform[] bones;
            public int poseHash=int.MinValue;
            public MeshFilter sourceFilter;
            public Mesh sourceMesh;
            public bool attachment,painted;
            public readonly List<Material> materials=new List<Material>();
            public Material[] appliedMaterials;
        }
        struct Marker { public Transform target; public Vector3 position; public bool bone; public Color color; }
        public CharacterViewport()
        {
            AddToClassList("character-viewport");
            var bar=new VisualElement();bar.AddToClassList("viewport-toolbar");Add(bar);
            Button(bar,"Вписать · F",()=>Frame());
            var views=new ToolbarMenu{text="Ракурс"};bar.Add(views);views.menu.AppendAction(L.Get("Спереди"),_=>View(0,0));views.menu.AppendAction(L.Get("Сбоку"),_=>View(90,0));views.menu.AppendAction(L.Get("Сзади"),_=>View(180,0));views.menu.AppendSeparator();views.menu.AppendAction(L.Get("Показать в Scene"),_=>FrameScene());
            fastNavigation=EditorPrefs.GetBool("ECA.Viewport.FastNavigation",true);
            var display=new ToolbarMenu{text="Вид"};bar.Add(display);display.menu.AppendAction(L.Get("Показывать крепления и IK-цели"),_=>showAttachments=!showAttachments,_=>showAttachments?DropdownMenuAction.Status.Checked:DropdownMenuAction.Status.Normal);display.menu.AppendAction(L.Get("Быстрая камера"),_=>{fastNavigation=!fastNavigation;EditorPrefs.SetBool("ECA.Viewport.FastNavigation",fastNavigation);nextRender=0;},_=>fastNavigation?DropdownMenuAction.Status.Checked:DropdownMenuAction.Status.Normal);
            var selection=new WorkshopDropdown(new List<string>{"Кости","Крепления"},0){tooltip="Какие точки выбирать мышью в 3D-области."};bar.Add(selection);selection.RegisterValueChangedCallback(e=>selectObjects=selection.index==1);
            var axes=new WorkshopDropdown(new List<string>{"Свободно","Ось X","Ось Y","Ось Z","Крен экрана"},0){name="transformAxis",tooltip="Свободное вращение трекболом, выбранная ось в системе координат сверху или крен вокруг направления взгляда. Цветные кольца можно перетаскивать."};bar.Add(axes);axes.RegisterValueChangedCallback(e=>axis=axes.index);
            int qualityIndex=Mathf.Clamp(EditorPrefs.GetInt("ECA.Viewport.Quality",1),0,2);maxResolution=new[]{1024,2048,3072}[qualityIndex];
            var quality=new WorkshopDropdown(new List<string>{"Экономно · 1024","Чётко · 2048","Максимум · 3072"},qualityIndex);quality.tooltip="Предел разрешения 3D-кадра. Пропорции сохраняются при любом размере окна.";bar.Add(quality);quality.RegisterValueChangedCallback(e=>{maxResolution=new[]{1024,2048,3072}[quality.index];EditorPrefs.SetInt("ECA.Viewport.Quality",quality.index);Invalidate();});
            performanceLabel=new Label("3D: покой"){tooltip="Частота отрисовки 3D-кадра во время движения камеры или анимации. Пометка «фон» означает, что Unity считает приложение неактивным. Частота показа окна также зависит от редактора."};performanceLabel.AddToClassList("viewport-caption");performanceLabel.AddToClassList("ws-performance");bar.Add(performanceLabel);
            var surface=new VisualElement();surface.AddToClassList("viewport-surface");Add(surface);
            image=new Image{scaleMode=ScaleMode.StretchToFill,focusable=true,tabIndex=0};image.AddToClassList("viewport-image");surface.Add(image);
            selectionLabel=new Label("ПКМ: вращение · СКМ: сдвиг · колесо: масштаб · ЛКМ: выбор/правка");selectionLabel.AddToClassList("viewport-caption");Add(selectionLabel);
            image.AddManipulator(new ViewportManipulator(this));
            image.RegisterCallback<KeyDownEvent>(KeyDown);image.RegisterCallback<KeyUpEvent>(KeyUp);image.RegisterCallback<FocusOutEvent>(e=>Up());
            ticker=schedule.Execute(Pump).Every(100);
            EditorApplication.update+=EditorTick;
        }
        void EditorTick(){if(dragging||cameraSettling||AnimationMode.InAnimationMode()||EditorApplication.isPlaying)Pump();}
        void Pump()
        {
            double now=EditorApplication.timeSinceStartup;if(panel==null||disposed||now<nextRender)return;
            bool active=dragging||cameraSettling||AnimationMode.InAnimationMode()||EditorApplication.isPlaying;
            nextRender=Math.Max(nextRender+(active?1.0/60:.1),now+.001);
            try{Navigate();RenderNow();if(active){MarkDirtyRepaint();RequestRepaint?.Invoke();EditorApplication.QueuePlayerLoopUpdate();}}catch(Exception e){Error?.Invoke(e.Message);}
        }
        static void Button(VisualElement parent,string label,Action action){parent.Add(new Button(action){text=label});}
        public void View(float y,float p){yaw=y;pitch=p;frameRequested=true;RenderNow();}
        public void Frame(){frameRequested=true;RenderNow();}
        public void FrameScene()
        {
            RenderNow();if(source==null)return;
            var bounds=Bounds();bounds.center+=WorldOrigin;
            var view=SceneView.lastActiveSceneView??EditorWindow.GetWindow<SceneView>();view.Frame(bounds,false);SceneView.RepaintAll();
        }
        public void Invalidate(){foreach(var proxy in proxies)proxy.poseHash=int.MinValue;visualHash=int.MinValue;}
        public void CancelNavigation(){navigationKeys.Clear();navigationTime=EditorApplication.timeSinceStartup;}
        void KeyDown(KeyDownEvent e)
        {
            if(e.keyCode==KeyCode.F&&!dragging){Frame();e.StopPropagation();return;}
            if(!dragging||button!=1)return;
            if(e.keyCode==KeyCode.Escape){Up();e.StopPropagation();return;}
            if(IsNavigation(e.keyCode)){navigationKeys.Add(e.keyCode);e.StopPropagation();}
        }
        void KeyUp(KeyUpEvent e){if(navigationKeys.Remove(e.keyCode))e.StopPropagation();}
        static bool IsNavigation(KeyCode key)=>key==KeyCode.W||key==KeyCode.A||key==KeyCode.S||key==KeyCode.D||key==KeyCode.Q||key==KeyCode.E||key==KeyCode.LeftShift||key==KeyCode.RightShift;
        void Navigate()
        {
            double now=EditorApplication.timeSinceStartup;float dt=Mathf.Clamp((float)(now-navigationTime),0,.1f);navigationTime=now;
            if(!dragging||button!=1||camera==null)return;
            Vector3 direction=Vector3.zero;
            if(navigationKeys.Contains(KeyCode.W))direction+=camera.transform.forward;
            if(navigationKeys.Contains(KeyCode.S))direction-=camera.transform.forward;
            if(navigationKeys.Contains(KeyCode.D))direction+=camera.transform.right;
            if(navigationKeys.Contains(KeyCode.A))direction-=camera.transform.right;
            if(navigationKeys.Contains(KeyCode.E))direction+=Vector3.up;
            if(navigationKeys.Contains(KeyCode.Q))direction-=Vector3.up;
            float speed=navigationKeys.Contains(KeyCode.LeftShift)||navigationKeys.Contains(KeyCode.RightShift)?3:1;
            pivot+=direction.normalized*Mathf.Max(.1f,radius)*dt*speed;
            if(direction.sqrMagnitude>0)cameraSettling=true;
        }
        GameObject NewObject(string name)
        {
            var go=new GameObject(name){hideFlags=HideFlags.HideAndDontSave};SceneManager.MoveGameObjectToScene(go,scene);return go;
        }
        void EnsureScene()
        {
            if(scene.IsValid())return;
            scene=EditorSceneManager.NewPreviewScene();
            camera=NewObject("ECA Preview Camera").AddComponent<Camera>();camera.enabled=false;camera.cameraType=CameraType.Preview;camera.scene=scene;
            camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=new Color(.065f,.085f,.12f);camera.fieldOfView=35;camera.nearClipPlane=.005f;camera.farClipPlane=10000;camera.allowHDR=false;camera.allowMSAA=false;
            var key=NewObject("ECA Preview Key").AddComponent<Light>();key.type=LightType.Directional;key.intensity=1.5f;key.transform.rotation=Quaternion.Euler(35,145,0);key.shadows=LightShadows.None;
            var fill=NewObject("ECA Preview Fill").AddComponent<Light>();fill.type=LightType.Directional;fill.intensity=.8f;fill.transform.rotation=Quaternion.Euler(20,-45,0);fill.shadows=LightShadows.None;
            overlayMaterial=new Material(Shader.Find("Hidden/ECA/ViewportOverlay")){hideFlags=HideFlags.HideAndDontSave};
            weightMaterial=new Material(Shader.Find("Hidden/ECA/Weights")){hideFlags=HideFlags.HideAndDontSave};
            lines=new Mesh{hideFlags=HideFlags.HideAndDontSave};points=new Mesh{hideFlags=HideFlags.HideAndDontSave};
            lines.MarkDynamic();points.MarkDynamic();
            lineRenderer=NewObject("ECA Bones and Axes").AddComponent<MeshRenderer>();lineRenderer.gameObject.AddComponent<MeshFilter>().sharedMesh=lines;lineRenderer.sharedMaterial=overlayMaterial;lineRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            pointRenderer=NewObject("ECA Bone Markers").AddComponent<MeshRenderer>();pointRenderer.gameObject.AddComponent<MeshFilter>().sharedMesh=points;pointRenderer.sharedMaterial=overlayMaterial;pointRenderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        void Rebuild(GameObject target,List<Renderer> renderers)
        {
            foreach(var p in proxies){if(p.filter!=null)Object.DestroyImmediate(p.filter.gameObject);if(p.baked!=null)Object.DestroyImmediate(p.baked);}proxies.Clear();source=target;frameRequested=true;
            foreach(var renderer in renderers)
            {
                if(!(renderer is MeshRenderer)&&!(renderer is SkinnedMeshRenderer))continue;
                var go=NewObject(renderer.name+" (preview)");var p=new Proxy{source=renderer,filter=go.AddComponent<MeshFilter>(),renderer=go.AddComponent<MeshRenderer>()};
                p.sourceFilter=renderer.GetComponent<MeshFilter>();p.attachment=renderer.GetComponentInParent<AttachmentSocket>()!=null;
                p.renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;p.renderer.receiveShadows=false;
                if(renderer is SkinnedMeshRenderer skin){p.baked=new Mesh{hideFlags=HideFlags.HideAndDontSave};p.bones=skin.bones;}
                proxies.Add(p);
            }
        }
        void RefreshStructure(GameObject target)
        {
            bool changed=source!=target;rendererCache.Clear();target.GetComponentsInChildren(true,rendererCache);
            rendererCache.RemoveAll(r=>!(r is MeshRenderer)&&!(r is SkinnedMeshRenderer));
            if(!changed){if(rendererCache.Count!=proxies.Count)changed=true;else for(int i=0;i<proxies.Count;i++)if(proxies[i].source!=rendererCache[i]){changed=true;break;}}
            if(changed)Rebuild(target,rendererCache);
            target.GetComponentsInChildren(true,socketCache);target.GetComponentsInChildren(true,gripCache);target.GetComponentsInChildren(true,controlCache);
            foreach(var p in proxies)
            {
                p.attachment=p.source.GetComponentInParent<AttachmentSocket>()!=null;
                if(p.source is SkinnedMeshRenderer skin)p.bones=skin.bones;
                p.source.GetSharedMaterials(p.materials);
                bool materialsChanged=p.appliedMaterials==null||p.appliedMaterials.Length!=p.materials.Count;
                if(!materialsChanged)for(int i=0;i<p.materials.Count;i++)if(p.appliedMaterials[i]!=p.materials[i]){materialsChanged=true;break;}
                if(materialsChanged){p.appliedMaterials=p.materials.ToArray();if(!p.painted)p.renderer.sharedMaterials=p.appliedMaterials;}
            }
            nextStructureCheck=EditorApplication.timeSinceStartup+.25;
        }
        int PoseHash(Proxy p,SkinnedMeshRenderer skin)
        {
            unchecked
            {
                int hash=skin.sharedMesh.GetHashCode();var inverse=skin.transform.worldToLocalMatrix;
                if(RigFittingTools.Pending(source))hash=hash*31+(source.transform.worldToLocalMatrix*skin.transform.localToWorldMatrix).GetHashCode();
                else foreach(var bone in p.bones)if(bone!=null)hash=hash*31+(inverse*bone.localToWorldMatrix).GetHashCode();
                for(int i=0;i<skin.sharedMesh.blendShapeCount;i++)hash=hash*31+skin.GetBlendShapeWeight(i).GetHashCode();
                return hash;
            }
        }
        void Synchronize()
        {
            var target=Source?.Invoke();if(target==null){if(proxies.Count>0){rendererCache.Clear();Rebuild(null,rendererCache);}markers.Clear();return;}
            if(source!=target||EditorApplication.timeSinceStartup>=nextStructureCheck)RefreshStructure(target);
            var origin=WorldOrigin;var weights=Weights?.Invoke();
            foreach(var p in proxies)
            {
                if(p.source==null)continue;
                bool visible=p.source.enabled&&p.source.gameObject.activeInHierarchy&&(!p.attachment||showAttachments);
                if(p.renderer.gameObject.activeSelf!=visible)p.renderer.gameObject.SetActive(visible);
                p.filter.transform.SetPositionAndRotation(p.source.transform.position-origin,p.source.transform.rotation);p.filter.transform.localScale=p.source.transform.lossyScale;
                if(p.source is SkinnedMeshRenderer skin)
                {
                    if(skin.sharedMesh==null){p.filter.sharedMesh=null;continue;}
                    if(p.sourceMesh!=skin.sharedMesh){p.sourceMesh=skin.sharedMesh;p.bones=skin.bones;p.poseHash=int.MinValue;}
                    bool painted=weights!=null&&weights.skin==skin&&weights.showColors&&weights.DisplayMesh!=null;
                    if(painted){if(!p.painted||p.filter.sharedMesh!=weights.DisplayMesh){p.filter.sharedMesh=weights.DisplayMesh;p.renderer.sharedMaterials=Enumerable.Repeat(weightMaterial,Mathf.Max(1,weights.DisplayMesh.subMeshCount)).ToArray();}}
                    else
                    {
                        int hash=PoseHash(p,skin);if(p.poseHash!=hash){skin.BakeMesh(p.baked);p.baked.RecalculateBounds();p.poseHash=hash;BakeCount++;}
                        if(p.filter.sharedMesh!=p.baked)p.filter.sharedMesh=p.baked;if(p.painted)p.renderer.sharedMaterials=p.appliedMaterials;
                    }
                    p.painted=painted;
                }
                else {var mesh=p.sourceFilter!=null?p.sourceFilter.sharedMesh:null;if(p.filter.sharedMesh!=mesh)p.filter.sharedMesh=mesh;}
            }
            markers.Clear();
            if(ShowBones?.Invoke()!=false)foreach(var bone in Bones?.Invoke()??Array.Empty<Transform>())if(bone!=null)markers.Add(new Marker{target=bone,position=bone.position-origin,bone=true,color=(IsSelected?.Invoke(bone)??bone==Selected?.Invoke())?new Color(1,.7f,.15f):new Color(.2f,.85f,1)});
            if(showAttachments)
            {
                foreach(var control in controlCache)if(control!=null)markers.Add(new Marker{target=control.transform,position=control.transform.position-origin,color=control.hint?Color.yellow:control.transform==target.GetComponent<CharacterPoseRig>()?.bodyTarget?Color.green:Color.magenta});
                foreach(var socket in socketCache)if(socket!=null)markers.Add(new Marker{target=socket.transform,position=socket.transform.position-origin,color=new Color(.2f,1,.55f)});
                foreach(var grip in gripCache)
                {
                    if(grip==null)continue;
                    if(grip.leftHandTarget!=null)markers.Add(new Marker{target=grip.leftHandTarget,position=grip.leftHandTarget.position-origin,color=new Color(1,.3f,.8f)});
                    if(grip.leftElbowHint!=null)markers.Add(new Marker{target=grip.leftElbowHint,position=grip.leftElbowHint.position-origin,color=Color.yellow});
                }
            }
            foreach(var point in ExtraPoints?.Invoke()??Enumerable.Empty<Vector3>())markers.Add(new Marker{position=point-origin,color=Color.green});
        }
        Bounds Bounds()
        {
            bool has=false;var bounds=new Bounds();
            foreach(var p in proxies)
            {
                if(p.filter.sharedMesh==null||!p.filter.gameObject.activeSelf)continue;
                var b=p.filter.sharedMesh.bounds;var m=p.filter.transform.localToWorldMatrix;
                for(int i=0;i<8;i++)
                {
                    var v=m.MultiplyPoint3x4(b.center+Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1)));
                    if(!has){bounds=new Bounds(v,Vector3.zero);has=true;}else bounds.Encapsulate(v);
                }
            }
            foreach(var marker in markers){if(!has){bounds=new Bounds(marker.position,Vector3.zero);has=true;}else bounds.Encapsulate(marker.position);}
            return has?bounds:new Bounds(Vector3.zero,Vector3.one);
        }
        void Fit()
        {
            var b=Bounds();pivot=b.center;radius=Mathf.Max(.05f,b.extents.magnitude);
            float aspect=Mathf.Max(.2f,image.contentRect.width/Mathf.Max(1,image.contentRect.height));
            float vertical=Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f),horizontal=vertical*aspect;
            var inverse=Quaternion.Inverse(Quaternion.Euler(pitch,yaw+180,0));distance=.1f;
            for(int i=0;i<8;i++)
            {
                var corner=inverse*Vector3.Scale(b.extents,new Vector3((i&1)==0?-1:1,(i&2)==0?-1:1,(i&4)==0?-1:1));
                distance=Mathf.Max(distance,Mathf.Max(Mathf.Abs(corner.x)/horizontal,Mathf.Abs(corner.y)/vertical)-corner.z);
            }
            distance*=1.12f;frameRequested=false;cameraSettling=false;
        }
        void Line(Vector3 a,Vector3 b,Color color){lineVertices.Add(a);lineVertices.Add(b);lineColors.Add(color);lineColors.Add(color);}
        void Gizmos()
        {
            var origin=source!=null?WorldOrigin:Vector3.zero;
            lineVertices.Clear();lineColors.Clear();pointVertices.Clear();pointColors.Clear();pointIndices.Clear();
            boneMarkers.Clear();foreach(var marker in markers)if(marker.bone)boneMarkers.Add(marker.target);
            foreach(var marker in markers)
            {
                if(marker.bone&&marker.target.parent!=null&&boneMarkers.Contains(marker.target.parent))Line(marker.position,marker.target.parent.position-origin,marker.color);
                float size=Mathf.Max(.002f,camera.WorldToViewportPoint(marker.position).z*.003f);int offset=pointVertices.Count;
                foreach(var v in Octa){pointVertices.Add(marker.position+v*size);pointColors.Add(marker.color);}foreach(int i in OctaTriangles)pointIndices.Add(offset+i);
            }
            var selected=Selected?.Invoke();if(selected!=null&&source!=null)
            {
                var p=GizmoPivot()-origin;var frame=HandleFrame?.Invoke()??selected.rotation;float length=radius*.15f;
                if(ShowTranslationHandles())
                {
                    length=TranslationHandleLength(p);
                    for(int a=1;a<=3;a++)
                    {
                        var direction=frame*AxisDirection(a);
                        var tip=p+direction*length;
                        var shoulder=tip-direction*length*.19f;
                        var wing=Vector3.Cross(camera.transform.forward,direction).normalized*length*.075f;
                        var color=a==1?Color.red:a==2?Color.green:new Color(.3f,.55f,1);
                        Line(p,tip,color);
                        Line(tip,shoulder+wing,color);Line(tip,shoulder-wing,color);
                    }
                }
                else
                {
                    Line(p,p+frame*Vector3.right*length,Color.red);Line(p,p+frame*Vector3.up*length,Color.green);Line(p,p+frame*Vector3.forward*length,new Color(.3f,.55f,1));
                }
                if(MoveTool?.Invoke()!=true&&CanEdit?.Invoke()!=false)
                    for(int a=1;a<=3;a++)for(int s=0;s<64;s++)Line(RingPoint(a,s*2*Mathf.PI/64),RingPoint(a,(s+1)*2*Mathf.PI/64),a==1?new Color(1,.25f,.2f):a==2?new Color(.2f,1,.35f):new Color(.25f,.55f,1));
            }
            if(source!=null)foreach(var segment in ExtraSegments?.Invoke()??Enumerable.Empty<(Vector3,Vector3)>())Line(segment.Item1-origin,segment.Item2-origin,new Color(.3f,1,.5f));
            lineIndices.Clear();for(int i=0;i<lineVertices.Count;i++)lineIndices.Add(i);
            lines.Clear();lines.SetVertices(lineVertices);lines.SetColors(lineColors);lines.SetIndices(lineIndices,MeshTopology.Lines,0);
            points.Clear();points.SetVertices(pointVertices);points.SetColors(pointColors);points.SetTriangles(pointIndices,0);
        }
        public void RenderNow()
        {
            if(disposed||panel==null)return;
            var rect=image.contentRect;
            if(float.IsNaN(rect.width)||float.IsNaN(rect.height)||float.IsInfinity(rect.width)||float.IsInfinity(rect.height)||rect.width<8||rect.height<8)return;
            EnsureScene();Synchronize();
            bool moving=fastNavigation&&(cameraSettling||(dragging&&(button==1||button==2)));
            int limit=moving?Mathf.Min(maxResolution,1280):maxResolution;
            float scale=Mathf.Min(EditorGUIUtility.pixelsPerPoint,limit/Mathf.Max(rect.width,rect.height));
            int width=Mathf.Max(8,Mathf.RoundToInt(rect.width*scale)),height=Mathf.Max(8,Mathf.RoundToInt(rect.height*scale));
            var desired=moving?motionTexture:fullTexture;
            if(desired==null||desired.width!=width||desired.height!=height)
            {
                if(desired!=null){if(camera.targetTexture==desired)camera.targetTexture=null;desired.Release();Object.DestroyImmediate(desired);}
                desired=new RenderTexture(width,height,24){hideFlags=HideFlags.HideAndDontSave};desired.Create();if(moving)motionTexture=desired;else fullTexture=desired;
            }
            if(texture!=desired){texture=desired;camera.targetTexture=texture;image.image=texture;visualHash=int.MinValue;}
            if(viewportSize!=rect.size){viewportSize=rect.size;frameRequested=true;}
            if(float.IsNaN(distance)||float.IsInfinity(distance)||distance<=0)frameRequested=true;
            if(frameRequested)Fit();
            var rotation=Quaternion.Euler(pitch,yaw+180,0);double cameraTime=EditorApplication.timeSinceStartup;
            if(!cameraInitialized||!cameraSettling){displayedPivot=pivot;displayedRotation=rotation;displayedDistance=distance;cameraInitialized=true;}
            else
            {
                float blend=1-Mathf.Exp(-28*Mathf.Clamp((float)(cameraTime-lastCameraTime),0,.05f));
                displayedPivot=Vector3.Lerp(displayedPivot,pivot,blend);displayedRotation=Quaternion.Slerp(displayedRotation,rotation,blend);displayedDistance=Mathf.Lerp(displayedDistance,distance,blend);
                if((displayedPivot-pivot).sqrMagnitude<.00000001f&&Quaternion.Angle(displayedRotation,rotation)<.01f&&Mathf.Abs(displayedDistance-distance)<.0001f)cameraSettling=false;
            }
            lastCameraTime=cameraTime;camera.transform.SetPositionAndRotation(displayedPivot-displayedRotation*Vector3.forward*displayedDistance,displayedRotation);camera.aspect=rect.width/rect.height;camera.nearClipPlane=.005f;camera.farClipPlane=Mathf.Max(100,distance+radius*50);
            int hash=VisualHash();double now=EditorApplication.timeSinceStartup;
            if(hash==visualHash&&now-lastRender<.5)return;visualHash=hash;lastRender=now;
            Gizmos();camera.Render();RenderCount++;
            if(fpsSampleTime<=0)fpsSampleTime=now;fpsSampleFrames++;
            bool activeView=dragging||cameraSettling||AnimationMode.InAnimationMode()||EditorApplication.isPlaying;
            if(now-fpsSampleTime>=.5){performanceLabel.text=L.Get(activeView?"3D: "+Mathf.RoundToInt((float)(fpsSampleFrames/(now-fpsSampleTime)))+" к/с"+(UnityEditorInternal.InternalEditorUtility.isApplicationActive?"":" · фон"):"3D: покой");fpsSampleTime=now;fpsSampleFrames=0;}
            var selected=Selected?.Invoke();if(!captionInitialized||captionTarget!=selected){captionTarget=selected;captionInitialized=true;selectionLabel.text=L.Get((selected!=null?selected.name+"  |  ":"")+"ЛКМ: править · Ctrl + клик: несколько костей · ПКМ + WASD: полёт · Q/E: высота · Shift: быстрее · F: весь персонаж");}
        }
        int VisualHash()
        {
            unchecked
            {
                int h=camera.transform.localToWorldMatrix.GetHashCode()*31+camera.aspect.GetHashCode();h=h*31+BakeCount;h=h*31+maxResolution;
                foreach(var p in proxies){h=h*31+p.filter.transform.localToWorldMatrix.GetHashCode();h=h*31+p.renderer.gameObject.activeSelf.GetHashCode();if(p.filter.sharedMesh!=null)h=h*31+p.filter.sharedMesh.GetHashCode();}
                foreach(var m in markers){h=h*31+m.position.GetHashCode();h=h*31+m.color.GetHashCode();}
                var selected=Selected?.Invoke();if(selected!=null)h=h*31+selected.localToWorldMatrix.GetHashCode();h=h*31+(Weights?.Invoke()?.Revision??0);return h;
            }
        }
        public Vector2 Project(Transform transform)
        {
            if(camera==null||source==null)return new Vector2(-10000,-10000);
            var v=camera.WorldToViewportPoint(transform.position-WorldOrigin);return new Vector2(v.x*image.contentRect.width,(1-v.y)*image.contentRect.height);
        }
        Transform Pick(Vector2 position)
        {
            var surface=ActiveDragSurface?.Invoke();
            if(surface!=null)
            {
                var ray=Ray(position);
                foreach(var proxy in proxies)
                    if(proxy.source!=null&&proxy.renderer.gameObject.activeSelf&&
                        (proxy.source.transform==surface||proxy.source.transform.IsChildOf(surface))&&
                        proxy.source.bounds.IntersectRay(ray,out float distance)&&distance>=0)
                        return surface;
            }
            Transform best=null;float closest=144;
            foreach(var marker in markers)
            {
                if(marker.target==null||(selectObjects||PreferControls?.Invoke()==true)==marker.bone)continue;
                var v=camera.WorldToViewportPoint(marker.position);if(v.z<=0)continue;
                var p=new Vector2(v.x*image.contentRect.width,(1-v.y)*image.contentRect.height);float d=(p-position).sqrMagnitude;
                if(d<closest){closest=d;best=marker.target;}
            }
            return best;
        }
        Ray Ray(Vector2 p)
        {
            var ray=camera.ViewportPointToRay(new Vector3(p.x/Mathf.Max(1,image.contentRect.width),1-p.y/Mathf.Max(1,image.contentRect.height),0));
            ray.origin+=WorldOrigin;return ray;
        }
        Vector3 GizmoPivot()=>HandlePivot?.Invoke()??Selected?.Invoke()?.position??Vector3.zero;
        static Vector3 AxisDirection(int index)=>index==1?Vector3.right:index==2?Vector3.up:Vector3.forward;
        bool ShowTranslationHandles()=>TranslationHandles?.Invoke()==true&&MoveTool?.Invoke()==true&&CanEdit?.Invoke()!=false;
        float TranslationHandleLength(Vector3 center)=>Mathf.Max(.01f,camera.WorldToViewportPoint(center).z)*
            2*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f)/Mathf.Max(1,image.contentRect.height)*56;

        Vector2 TranslationAxisPixels(Vector3 center,Vector3 direction,float length)=>
            ScreenPoint(center+direction*length)-ScreenPoint(center);

        int PickTranslationAxis(Vector2 point)
        {
            var selection=Selected?.Invoke();
            if(selection==null||!ShowTranslationHandles())return 0;
            var center=GizmoPivot()-WorldOrigin;
            var screen=ScreenPoint(center);
            var frame=HandleFrame?.Invoke()??selection.rotation;
            var length=TranslationHandleLength(center);
            int best=0;float closest=64;
            for(int a=1;a<=3;a++)
            {
                var pixels=TranslationAxisPixels(center,frame*AxisDirection(a),length);
                if(pixels.sqrMagnitude<144)continue;
                var ratio=Vector2.Dot(point-screen,pixels)/pixels.sqrMagnitude;
                if(ratio<.20f||ratio>1.15f)continue;
                var distance=(point-(screen+Mathf.Min(1f,ratio)*pixels)).sqrMagnitude;
                if(distance<closest){closest=distance;best=a;}
            }
            return best;
        }
        Vector3 RingPoint(int a,float angle)
        {
            var center=GizmoPivot()-WorldOrigin;var frame=HandleFrame?.Invoke()??Selected().rotation;
            float r=Mathf.Max(.01f,camera.WorldToViewportPoint(center).z)*2*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f)/Mathf.Max(1,image.contentRect.height)*52;
            var x=a==1?Vector3.up:Vector3.right;var y=a==3?Vector3.up:Vector3.forward;
            return center+frame*(x*Mathf.Cos(angle)+y*Mathf.Sin(angle))*r;
        }
        Vector2 ScreenPoint(Vector3 point){var p=camera.WorldToViewportPoint(point);return new Vector2(p.x*image.contentRect.width,(1-p.y)*image.contentRect.height);}
        int PickRing(Vector2 p)
        {
            if(Selected?.Invoke()==null||MoveTool?.Invoke()==true||CanEdit?.Invoke()==false)return 0;
            int best=0;float distance=36;
            for(int a=1;a<=3;a++)for(int s=0;s<64;s++)
            {
                var x=ScreenPoint(RingPoint(a,s*2*Mathf.PI/64));var y=ScreenPoint(RingPoint(a,(s+1)*2*Mathf.PI/64));var d=y-x;
                float v=(p-(x+d*Mathf.Clamp01(Vector2.Dot(p-x,d)/Mathf.Max(.0001f,d.sqrMagnitude)))).sqrMagnitude;if(v<distance){distance=v;best=a;}
            }
            return best;
        }
        bool PlaneVector(Vector2 p,out Vector3 value)
        {
            var ray=Ray(p);var plane=new Plane(dragAxis,dragPivot);if(plane.Raycast(ray,out float hit)){value=ray.GetPoint(hit)-dragPivot;return value.sqrMagnitude>.0000001f;}value=Vector3.zero;return false;
        }
        Vector3 Ball(Vector2 p,Vector2 center)
        {
            var v=(p-center)/Mathf.Max(45,Mathf.Min(image.contentRect.width,image.contentRect.height)*.25f);v.y=-v.y;float length=v.sqrMagnitude;
            return length<=1?new Vector3(v.x,v.y,Mathf.Sqrt(1-length)):new Vector3(v.x,v.y,0).normalized;
        }
        void Down(PointerDownEvent e)
        {
            if(camera==null||source==null)return;
            image.Focus();CancelNavigation();nextRender=0;fpsSampleTime=EditorApplication.timeSinceStartup;fpsSampleFrames=0;
            button=e.button;pointerId=e.pointerId;lastPointer=e.localPosition;dragging=true;painting=false;editTarget=null;pendingSelectionToggle=null;ringAxis=translationAxis=0;
            if(button==0&&!e.altKey)
            {
                if(PointPlacement?.Invoke()==true){dragging=false;PlacePoint?.Invoke(Ray(lastPointer));e.StopPropagation();return;}
                var w=Weights?.Invoke();
                if(w!=null&&w.enabled&&CanEdit?.Invoke()!=false){w.BeginStroke();painting=true;Paint(lastPointer);}
                else
                {
                    bool additive=e.ctrlKey||e.commandKey;
                    if(!additive)translationAxis=PickTranslationAxis(lastPointer);
                    if(translationAxis>0)
                    {
                        editTarget=Selected();
                        dragAxis=(HandleFrame?.Invoke()??editTarget.rotation)*AxisDirection(translationAxis);
                        var center=GizmoPivot()-WorldOrigin;
                        var length=TranslationHandleLength(center);
                        dragAxisPixelsPerUnit=TranslationAxisPixels(center,dragAxis,length)/length;
                    }
                    else
                    {
                        var hitBone=Pick(lastPointer);
                        if(hitBone==null&&!additive)ringAxis=PickRing(lastPointer);
                        editTarget=ringAxis>0?Selected():hitBone;
                        if(editTarget!=null&&ringAxis==0)
                        {
                            if(SelectWithModifiers!=null)
                            {
                                if(additive&&IsSelected?.Invoke(editTarget)==true)pendingSelectionToggle=editTarget;
                                else if(!SelectWithModifiers(editTarget,additive))editTarget=null;
                            }
                            else Picked?.Invoke(editTarget);
                        }
                    }
                }
                if(ringAxis>0){dragAxis=(HandleFrame?.Invoke()??editTarget.rotation)*AxisDirection(ringAxis);dragPivot=GizmoPivot();dragPlaneValid=PlaneVector(lastPointer,out dragVector);}
            }
            image.CapturePointer(pointerId);e.StopPropagation();
        }
        void Paint(Vector2 position)
        {
            var w=Weights?.Invoke();if(w!=null&&w.Raycast(Ray(position),out var hit))w.Paint(hit.point);
        }
        void Move(PointerMoveEvent e)
        {
            if(!dragging)return;var position=(Vector2)e.localPosition;var previous=lastPointer;var delta=position-lastPointer;lastPointer=position;
            if(painting){Paint(position);return;}
            float units=2*distance*Mathf.Tan(camera.fieldOfView*Mathf.Deg2Rad*.5f)/Mathf.Max(1,image.contentRect.height);
            if(button==1||(button==0&&e.altKey)){yaw+=delta.x*.4f;pitch=Mathf.Clamp(pitch+delta.y*.4f,-85,85);cameraSettling=true;nextRender=0;}
            else if(button==2){pivot-=camera.transform.right*delta.x*units; pivot+=camera.transform.up*delta.y*units;cameraSettling=true;nextRender=0;}
            else if(button==0&&editTarget!=null&&CanEdit?.Invoke()!=false)
            {
                if(!editStarted){BeginEdit?.Invoke(editTarget);editStarted=true;}
                float factor=e.shiftKey ? .2f : 1;var translation=(camera.transform.right*delta.x-camera.transform.up*delta.y)*units*factor;
                if(translationAxis>0)
                {
                    float distanceOnAxis=Vector2.Dot(delta,dragAxisPixelsPerUnit)/dragAxisPixelsPerUnit.sqrMagnitude;
                    Edit?.Invoke(editTarget,dragAxis*(distanceOnAxis*factor),Quaternion.identity);
                    return;
                }
                var center=ScreenPoint(GizmoPivot()-WorldOrigin);
                var rotation=camera.transform.rotation*Quaternion.FromToRotation(Ball(previous,center),Ball(position,center))*Quaternion.Inverse(camera.transform.rotation);rotation=Quaternion.SlerpUnclamped(Quaternion.identity,rotation,factor);
                if(axis>0&&axis<=3){var a=(HandleFrame?.Invoke()??editTarget.rotation)*(axis==1?Vector3.right:axis==2?Vector3.up:Vector3.forward);translation=a*(delta.x-delta.y)*units*factor;rotation=Quaternion.AngleAxis((delta.x-delta.y)*.4f*factor,a);}
                if(axis==4)rotation=Quaternion.AngleAxis((delta.x-delta.y)*.4f*factor,camera.transform.forward);
                if(ringAxis>0){float angle=(delta.x-delta.y)*.4f;if(PlaneVector(position,out var next)){if(dragPlaneValid)angle=Vector3.SignedAngle(dragVector,next,dragAxis);dragVector=next;dragPlaneValid=true;}rotation=Quaternion.AngleAxis(angle*factor,dragAxis);}
                Edit?.Invoke(editTarget,MoveTool?.Invoke()==true?translation:Vector3.zero,MoveTool?.Invoke()==true?Quaternion.identity:rotation);
            }
        }
        void Up()
        {
            CancelNavigation();if(!dragging)return;dragging=false;
            var toggle=editStarted?null:pendingSelectionToggle;pendingSelectionToggle=null;
            if(painting)Weights?.Invoke()?.EndStroke();else if(editTarget!=null&&editStarted)EndEdit?.Invoke(editTarget);
            if(toggle!=null)SelectWithModifiers?.Invoke(toggle,true);
            painting=false;editStarted=false;editTarget=null;if(image.HasPointerCapture(pointerId))image.ReleasePointer(pointerId);SceneView.RepaintAll();
        }
        public void EndInteraction()=>Up();
        public void Dispose()
        {
            if(disposed)return;Up();disposed=true;ticker.Pause();EditorApplication.update-=EditorTick;
            if(camera!=null)camera.targetTexture=null;
            if(fullTexture!=null){fullTexture.Release();Object.DestroyImmediate(fullTexture);}if(motionTexture!=null){motionTexture.Release();Object.DestroyImmediate(motionTexture);}texture=null;image.image=null;
            foreach(var p in proxies)if(p.baked!=null)Object.DestroyImmediate(p.baked);proxies.Clear();
            if(lines!=null)Object.DestroyImmediate(lines);if(points!=null)Object.DestroyImmediate(points);
            if(overlayMaterial!=null)Object.DestroyImmediate(overlayMaterial);if(weightMaterial!=null)Object.DestroyImmediate(weightMaterial);
            if(scene.IsValid())EditorSceneManager.ClosePreviewScene(scene);scene=default;
        }
        sealed class ViewportManipulator : PointerManipulator
        {
            readonly CharacterViewport view;
            public ViewportManipulator(CharacterViewport view){this.view=view;}
            protected override void RegisterCallbacksOnTarget()
            {
                target.RegisterCallback<PointerDownEvent>(Down);target.RegisterCallback<PointerMoveEvent>(Move);target.RegisterCallback<PointerUpEvent>(Up);target.RegisterCallback<PointerCancelEvent>(Cancel);target.RegisterCallback<PointerCaptureOutEvent>(CaptureOut);target.RegisterCallback<WheelEvent>(Wheel);
            }
            protected override void UnregisterCallbacksFromTarget()
            {
                target.UnregisterCallback<PointerDownEvent>(Down);target.UnregisterCallback<PointerMoveEvent>(Move);target.UnregisterCallback<PointerUpEvent>(Up);target.UnregisterCallback<PointerCancelEvent>(Cancel);target.UnregisterCallback<PointerCaptureOutEvent>(CaptureOut);target.UnregisterCallback<WheelEvent>(Wheel);
            }
            void Down(PointerDownEvent e){try{view.Down(e);}catch(Exception error){view.Error?.Invoke(error.Message);}}
            void Move(PointerMoveEvent e){try{view.Move(e);}catch(Exception error){view.Error?.Invoke(error.Message);view.Up();}}
            void Up(PointerUpEvent e){view.Up();e.StopPropagation();}
            void CaptureOut(PointerCaptureOutEvent e){view.Up();}
            void Cancel(PointerCancelEvent e){view.Up();}
            void Wheel(WheelEvent e){view.distance=Mathf.Clamp(view.distance*Mathf.Exp(e.delta.y*.04f),view.radius*.15f,view.radius*50);view.cameraSettling=true;view.nextRender=0;e.StopPropagation();}
        }
    }
}
