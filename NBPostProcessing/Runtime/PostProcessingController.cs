using UnityEngine;
#if CINIMACHINE_3_0
using Unity.Cinemachine;
#endif
#if UNITY_EDITOR
using UnityEditor.AnimatedValues;
using UnityEditor;
#endif

namespace NBShader
{
    public enum OverlayTextureBlendMode
    {
        [InspectorName("相乘")]
        Multiply = 0,
        [InspectorName("相加")]
        Add = 1
    }

    [ExecuteInEditMode]
    public class PostProcessingController : MonoBehaviour
    {
        #if UNITY_EDITOR
        private const int FoldoutCount = 16;
        public AnimBool[] AnimBools = new AnimBool[FoldoutCount];

        public void EnsureAnimBools()
        {
            // 已序列化的组件仍可能只有 10 项。保留旧索引及折叠状态。
            if (AnimBools == null || AnimBools.Length < FoldoutCount)
                System.Array.Resize(ref AnimBools, FoldoutCount);
            for (int i = 0; i < AnimBools.Length; i++)
                AnimBools[i] ??= new AnimBool();
        }
        #endif
        [SerializeField]
        private PostProcessingManager _manager;
        
        public int index
        {
            get
            {
                return _index;
            }
        }
        private int _index;
        public void SetIndex(int controllerIndex)
        {
            _index = controllerIndex;
        }
        
        public Transform customScreenCenterTransform;
        public Vector2 customScreenCenterPos = new Vector2(0.5f, 0.5f);
        private Vector2 _lastCustomScreenCenterPos = new Vector2(0.5f, 0.5f);
        public bool chromaticAberrationToggle = false;
        [Min(0f)]
        public float caFromDistort = 1f;
        public float chromaticAberrationIntensity = 0.2f;
        [Min(0.0001f)]
        public float chromaticAberrationPos = 0.5f;
        [Min(0.0001f)]
        public float chromaticAberrationRange = 0.5f;
        public bool distortSpeedToggle = false;
        public bool distortScreenUVMode = false;
        public Texture2D distortSpeedTexture;
        public float distortTextureMidValue = 1;
        public Vector4 distortSpeedTexSt = new Vector4(30,1,0,0);
        public float distortSpeedIntensity = 1f;
        [Min(0.0001f)]
        public float distortSpeedPosition = 0.5f;
        [Min(0.0001f)]
        public float distortSpeedRange = 1f;
        public float distortSpeedMoveSpeedX = 0.1f;
        public float distortSpeedMoveSpeed = -0.5f;//因为老的做法是没有X偏移的，只有Y的偏移，不改变量兼容老做法。
        private readonly int _distortSpeedTextureID = Shader.PropertyToID("_SpeedDistortMap");
        private readonly int _distortSpeedTextureStID = Shader.PropertyToID("_SpeedDistortMap_ST");

        // 与贴图扭曲独立，复用本控制器的屏幕中心。正值放大，负值收缩。
        public bool fishEyeToggle = false;
        [Range(-1f, 1f)] public float fishEyeIntensity = 0.7f;
        [Range(0f, 2f)] public float fishEyeRadius = 0.4f; // 以屏高为单位。
        [Range(1f, 8f)] public float fishEyePower = 1.5f;
        [Range(0f, 1f)] public float fishEyeFeather = 0.25f;

        internal float EffectiveFishEyeIntensity =>
            fishEyeToggle && fishEyeRadius > 0f ? Mathf.Clamp(fishEyeIntensity, -1f, 1f) : 0f;

        public bool radialBlurToggle = false;
        [Min(0f)]
        public float radialBlurFromDistort = 1f;
        [Range(1,12)]
        public int radialBlurSampleCount = 4;
        public float radialBlurIntensity = 1;
        [Min(0.0001f)]
        public float radialBlurPos = 0.5f;
        [Min(0.0001f)]
        public float radialBlurRange = 0.5f;

        // 画面震动只变换屏幕采样坐标，不依赖 Cinemachine，也不写相机 Transform。
        public bool uvShakeToggle = false;
        [Range(0f, 2f)] public float uvShakeIntensity = 1f;
        public Vector2 uvShakeAmplitude = new Vector2(1.2f, 0.8f); // 两轴均以画面高度的百分比表示。
        [Range(0f, 30f)] public float uvShakeFrequency = 7f;
        [Range(0f, 10f)] public float uvShakeRotation = 0.4f;
        public bool uvShakeManualTime = false;
        public float uvShakeTime = 0f; // 秒。手动模式可由 Timeline 直接采样，回拖不累积误差。

        internal float EffectiveUVShakeIntensity =>
            uvShakeToggle && uvShakeFrequency > 0f && (uvShakeAmplitude != Vector2.zero || uvShakeRotation > 0f)
                ? Mathf.Clamp(uvShakeIntensity, 0f, 2f) : 0f;

        #if CINIMACHINE_3_0
            public bool cameraShakeToggle = false;
            public CinemachineCamera cinemachineCamera;
            public float cameraShakeIntensity;
        #endif
        
        public bool overlayTextureToggle = false;
        public bool overlayTexturePolarCoordMode = false;
        public OverlayTextureBlendMode overlayTextureBlendMode = OverlayTextureBlendMode.Multiply;
        public Texture2D overlayTexture;
        private readonly int _overlayTextureID = Shader.PropertyToID("_TextureOverlay");
        private readonly int _overlayTextureStID = Shader.PropertyToID("_TextureOverlay_ST");
        private readonly int _overlayTextureBlendModeID = Shader.PropertyToID("_TextureOverlayBlendMode");
        private readonly int _textureOverlayAnimProperty = Shader.PropertyToID("_TextureOverlayAnim");
        private readonly int _textureOverlayMaskProperty = Shader.PropertyToID("_TextureOverlayMask");
        private readonly int _textureOverlayMaskStProperty = Shader.PropertyToID("_TextureOverlayMask_ST");
        public Vector4 overlayTextureSt = new Vector4(1, 1, 0, 0);
        public Vector2 overlayTextureAnim = new Vector2(0, 0); 
        public float overlayTextureIntensity = 1f;
        public Texture2D overlayMaskTexture;
        public Vector4 overlayMaskTextureSt;
        
        public bool flashToggle = false;
        [Range(0,1)]
        public float flashIntensity = 1f;
        [Range(0,1)]
        public float flashInvertIntensity = 1f;
        [Min(0f)]
        public float flashDeSaturateIntensity = 1f;
        public float flashGradientRange = 0.25f;
        public float flashContrast = 0.5f;
        [ColorUsage(false, true)]
        public Color flashColor = new Color(0f,0f,0f,1f);
        [ColorUsage(false, true)]
        public Color blackFlashColor = new Color(1f,1f,1f,1f);
        private readonly int _flashTextureProperty = Shader.PropertyToID("_FlashTexture");
        public bool flashTextureToggle = true;
        public Texture2D flashTexture;
        public Vector4 flashTextureScaleOffset = new Vector4(10f,0.1f,0f,0f);
        public bool flashTexturePolarCoordMode = true;
        public Vector2 flashVec = new Vector2(0, 0.05f);
        // x：遮罩过渡位置；y：遮罩过渡范围。保留 Vector2 字段以兼容旧项目，GUI 中拆为两个 Float。
        public Vector2 flashVecZW = new Vector2(0.2f, 0.2f);
        [Min(0f)]
        public float flashTextureMaskIntensity = 1f;
        public float flashTextureIntensity = 1f;
        
        public bool vignetteToggle = false;
        public Color vignetteColor = Color.black;
        private readonly int _vignetteColorID = Shader.PropertyToID("_VignetteColor");
        public float vignetteIntensity = 1;
        public float vignetteRoundness = 1;
        public float vignetteSmothness = 10;
        [Range(0,1)]
        public float vignetteFill = 0f;

        public void InitController()
        {
            if (this.isActiveAndEnabled == false)
            {
                return;
            }

            _manager = PostProcessingManager.Instance;
            
            _manager.InitController(this);
            InitAllSettings();
            
        }

        void InitAllSettings()
        {
            SetScreenCenterPos();
            SetToggles();
            SetUVFromDistort();
            SetTexture();
            #if CINIMACHINE_3_0
                InitCinemachineCamera();
            #endif
        }

        void SetScreenCenterPos()
        {
            if (customScreenCenterTransform)
            {
                Camera screenCamera = Camera.main;
                if (screenCamera)
                {
                    Vector3 viewportPosition =
                        screenCamera.WorldToViewportPoint(customScreenCenterTransform.position);
                    customScreenCenterPos = new Vector2(viewportPosition.x, viewportPosition.y);
                }
            }

            PostProcessingManager.customScreenCenterPos = customScreenCenterPos;
            _lastCustomScreenCenterPos = customScreenCenterPos;
        }

        void SetUVFromDistort()
        {
            PostProcessingManager.isDistortScreenUVMode = distortScreenUVMode;
            PostProcessingManager.caFromDisturbanceMaskIntensity = Mathf.Max(0f, caFromDistort);
            PostProcessingManager.radialBlurFromDisturbanceMaskIntensity = Mathf.Max(0f, radialBlurFromDistort);
        }

        private void SetTexture()
        {
            if(PostProcessingManager.material == null) return;
            if (distortSpeedToggle)
            {
                if (distortSpeedTexture != null)
                {
                    PostProcessingManager.material.SetTexture(_distortSpeedTextureID, distortSpeedTexture);
                    PostProcessingManager.distortTextureMidValue = distortTextureMidValue;
                }
                else
                {
                    PostProcessingManager.material.SetTexture(_distortSpeedTextureID, null);
                }
            }

            if (flashToggle && flashTextureToggle)
            {
                PostProcessingManager.material.SetTexture(_flashTextureProperty, flashTexture);
                if (flashTexturePolarCoordMode)
                {
                    PostProcessingManager.flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_FLASHTEXTURE_POLLARCOORD);
                }
                else
                {
                    PostProcessingManager.flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_FLASHTEXTURE_POLLARCOORD);
                }
            }
            else
            {
                PostProcessingManager.material.SetTexture(_flashTextureProperty, null);
                PostProcessingManager.flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_FLASHTEXTURE_POLLARCOORD);
            }

            if (overlayTextureToggle)
            {
                if (index == PostProcessingManager.laseUpdateControllerIndex)
                {
                    PostProcessingManager.material.SetInteger(_overlayTextureBlendModeID,
                        (int)overlayTextureBlendMode);
                }

                if (overlayTexturePolarCoordMode)
                {
                    PostProcessingManager.flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_OVERLAYTEXTURE_POLLARCOORD);
                }
                else
                {
                    PostProcessingManager.flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_OVERLAYTEXTURE_POLLARCOORD);
                }
                
                if (overlayTexture)
                {
                    Debug.Log("SetOverlayTexture");
                    PostProcessingManager.material.SetTexture(_overlayTextureID,overlayTexture);
                }
                else
                {
                    Debug.Log("ClearOverlayTexture");
                    PostProcessingManager.material.SetTexture(_overlayTextureID,null);
                }

                if (overlayMaskTexture)
                {
                    Debug.Log("SetOverlayMaskTexture");
                    PostProcessingManager.material.SetTexture(_textureOverlayMaskProperty,overlayMaskTexture);
                    PostProcessingManager.flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_OVERLAYTEXTURE_MASKMAP);
                }
                else
                {
                    Debug.Log("ClearOverlayMaskTexture");
                    PostProcessingManager.flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_OVERLAYTEXTURE_MASKMAP);
                }
            }
            
        }

        private void SetToggles()
        {
            SetBit(ref PostProcessingManager.chromaticAberrationToggles,index,chromaticAberrationToggle);
            SetBit(ref PostProcessingManager.distortSpeedToggles,index,distortSpeedToggle);
            #if CINIMACHINE_3_0
            SetBit(ref PostProcessingManager.cameraShakeToggles,index,cameraShakeToggle);
            #endif
            SetBit(ref PostProcessingManager.overlayTextureToggles,index,overlayTextureToggle);
            SetBit(ref PostProcessingManager.flashToggles,index,flashToggle);
            SetBit(ref PostProcessingManager.flashTextureToggles,index,flashToggle && flashTextureToggle);
            SetBit(ref PostProcessingManager.radialBlurToggles,index,radialBlurToggle);
            SetBit(ref PostProcessingManager.vignetteToggles,index,vignetteToggle);
            if (index < PostProcessingManager.ControllerCapacity)
            {
                SetBit(ref PostProcessingManager.uvShakeToggles, index, uvShakeToggle);
                SetBit(ref PostProcessingManager.fishEyeToggles, index, fishEyeToggle);
            }
            _lastUVShakeToggle = uvShakeToggle;
            _lastFishEyeToggle = fishEyeToggle;

    #if UNITY_EDITOR
            SetTexture();
    #endif
            
        }

        private void ClearToggles()
        {
            SetBit(ref PostProcessingManager.chromaticAberrationToggles,index,false);
            SetBit(ref PostProcessingManager.distortSpeedToggles,index,false);
            #if CINIMACHINE_3_0
            SetBit(ref PostProcessingManager.cameraShakeToggles,index,false);
            #endif
            SetBit(ref PostProcessingManager.overlayTextureToggles,index,false);
            SetBit(ref PostProcessingManager.flashToggles,index,false);
            SetBit(ref PostProcessingManager.flashTextureToggles,index,false);
            SetBit(ref PostProcessingManager.radialBlurToggles,index,false);
            SetBit(ref PostProcessingManager.vignetteToggles,index,false);
            if (index < PostProcessingManager.ControllerCapacity)
            {
                SetBit(ref PostProcessingManager.uvShakeToggles, index, false);
                SetBit(ref PostProcessingManager.fishEyeToggles, index, false);
            }
        }

        private bool _lastChormaticAberrationToggle = false;
        private bool _lastDistortSpeedToggle = false;
        #if CINIMACHINE_3_0
        private bool _lastCamerashakeToggle = false;
        #endif
        private bool _lastOverlayTextureToggle = false;
        private bool _lastFlashToggle= false;
        private bool _lastFlashTextureToggle = true;
        private bool _lastRadialBlurToggle= false;
        private bool _lastVignetteToggle= false;
        private bool _lastUVShakeToggle;
        private bool _lastFishEyeToggle;

        bool checkIfToggleChanged(ref bool lastTogggle, bool currentToggle)
        {
            if (lastTogggle != currentToggle)
            {
                lastTogggle = currentToggle;
                return true;
            }
            else
            {
                return false;
            }
        }
        
        

        private static void SetBit(ref int bit, int index,bool bitToggle)
        {
            if (bitToggle)
            {
                bit |= (1 << index);
            }
            else
            {
                bit &= ~(1 << index);
            }
        }

    #if UNITY_EDITOR
            void FindManager()
            {
                UnityEditor.Selection.activeObject = _manager.gameObject;
            }
    #endif

        #if CINIMACHINE_3_0
            #if UNITY_EDITOR
            public void FindVirtualCamera()
            {
                UnityEditor.Selection.activeObject = _manager.currentVirtualCamera;
            }
            #endif

            public void InitCinemachineCamera()
            {
                if (cinemachineCamera)
                {
                    if (!cinemachineCamera.gameObject.TryGetComponent<CinemachineBasicMultiChannelPerlin>(out var _perlin))
                    {
                        _perlin = cinemachineCamera.gameObject.AddComponent<CinemachineBasicMultiChannelPerlin>();
                    }

                    #if  UNITY_EDITOR
                        if (_perlin)
                        {
                            if (_perlin.NoiseProfile == null)
                            {
                                _perlin.NoiseProfile =
                                        UnityEditor.AssetDatabase.LoadAssetAtPath<NoiseSettings>(
                                            "Packages/com.xuanxuan.nb.fx/NBPostProcessing/3DPostionShake.asset");
                                _perlin.FrequencyGain = 5f; //做一个自定义
                            }
                            _perlin.AmplitudeGain = 0f; //一开始先不要震动
                        }

                        if (_manager)
                        {
                            _manager.currentVirtualCamera = cinemachineCamera;
                        }
                    #endif
                }
                
            }
        #endif


        private void OnEnable()
        {
            // Debug.Log("InitController");
            InitController();
            #if UNITY_EDITOR
                // 注册编辑器帧更新事件
                EditorApplication.update += ControllerEditorUpdate;
                _manager.ReRegistEditorUpdate();//保证Manager的注册在最后
            #endif
        }

        private void OnDisable()
        {
            // Debug.Log("EndController");
            EndController();
            #if UNITY_EDITOR
                    // 注册编辑器帧更新事件
                    EditorApplication.update -= ControllerEditorUpdate;
            #endif
        }
             
        bool isFirstUpdate = true;
        // Update is called once per frame
        void Update()
        {
            if (isFirstUpdate)
            {
                isFirstUpdate = false;
                return;
            }
            if(!PostProcessingManager.material) return;
    //#if UNITY_EDITOR
            //Odin的ToggleGroup和OnValueChange功能冲突，导致不一定生效。不好调试。所以用手动的方式更新。
            bool isToggleChanged = false;
            isToggleChanged |= checkIfToggleChanged(ref _lastChormaticAberrationToggle, chromaticAberrationToggle);
            isToggleChanged |= checkIfToggleChanged(ref _lastDistortSpeedToggle, distortSpeedToggle);
            #if CINIMACHINE_3_0
            isToggleChanged |= checkIfToggleChanged(ref _lastCamerashakeToggle, cameraShakeToggle);
            #endif
            isToggleChanged |= checkIfToggleChanged(ref _lastOverlayTextureToggle, overlayTextureToggle);
            isToggleChanged |= checkIfToggleChanged(ref _lastFlashToggle, flashToggle);
            isToggleChanged |= checkIfToggleChanged(ref _lastFlashTextureToggle, flashTextureToggle);
            isToggleChanged |= checkIfToggleChanged(ref _lastRadialBlurToggle, radialBlurToggle);
            isToggleChanged |= checkIfToggleChanged(ref _lastVignetteToggle, vignetteToggle);
            isToggleChanged |= checkIfToggleChanged(ref _lastUVShakeToggle, uvShakeToggle);
            isToggleChanged |= checkIfToggleChanged(ref _lastFishEyeToggle, fishEyeToggle);
            if (isToggleChanged)
            {
                SetToggles();
            }
    //#endif

            if (customScreenCenterTransform || customScreenCenterPos != _lastCustomScreenCenterPos)
            {
                SetScreenCenterPos();
            }
            
            
            if (uvShakeToggle && index < PostProcessingManager.ControllerCapacity && _manager)
                _manager.SubmitUVShake(this);

            if (fishEyeToggle && index < PostProcessingManager.ControllerCapacity && _manager)
                _manager.SubmitFishEye(this);

            if (chromaticAberrationToggle)
            {
                PostProcessingManager.caFromDisturbanceMaskIntensity =
                    Mathf.Max(PostProcessingManager.caFromDisturbanceMaskIntensity, caFromDistort);
                PostProcessingManager.chromaticAberrationIntensity =
                    Mathf.Max(PostProcessingManager.chromaticAberrationIntensity, chromaticAberrationIntensity);
                PostProcessingManager.chromaticAberrationPos =
                    Mathf.Max(PostProcessingManager.chromaticAberrationPos, chromaticAberrationPos); 
                PostProcessingManager.chromaticAberrationRange =
                    Mathf.Max(PostProcessingManager.chromaticAberrationRange, chromaticAberrationRange);
            }

            if (distortSpeedToggle)
            {
                if (index == PostProcessingManager.laseUpdateControllerIndex)
                {
                    //只有这里才会更新Scale
                    PostProcessingManager.material.SetVector(_distortSpeedTextureStID, distortSpeedTexSt);
                }

                PostProcessingManager.distortSpeedIntensity =
                    Mathf.Max(PostProcessingManager.distortSpeedIntensity, distortSpeedIntensity);
                PostProcessingManager.distortSpeedPosition =
                    Mathf.Max(PostProcessingManager.distortSpeedPosition, distortSpeedPosition);
                PostProcessingManager.distortSpeedRange =
                    Mathf.Max(PostProcessingManager.distortSpeedRange, distortSpeedRange);
                PostProcessingManager.distortSpeedMoveSpeedX =
                    Mathf.Abs(PostProcessingManager.distortSpeedMoveSpeedX) > Mathf.Abs(distortSpeedMoveSpeedX)
                        ? PostProcessingManager.distortSpeedMoveSpeedX
                        : distortSpeedMoveSpeedX;
                PostProcessingManager.distortSpeedMoveSpeedY =
                    Mathf.Abs(PostProcessingManager.distortSpeedMoveSpeedY) > Mathf.Abs(distortSpeedMoveSpeed)
                        ? PostProcessingManager.distortSpeedMoveSpeedY
                        : distortSpeedMoveSpeed;
            }

            #if CINIMACHINE_3_0
            if (cameraShakeToggle)
            {
                PostProcessingManager.cameraShakeIntensity =
                    Mathf.Max(PostProcessingManager.cameraShakeIntensity, cameraShakeIntensity);

            }
            #endif

            if (overlayTextureToggle)
            {
                if (index == PostProcessingManager.laseUpdateControllerIndex)
                {
                    PostProcessingManager.material.SetVector(_overlayTextureStID, overlayTextureSt);
                    PostProcessingManager.material.SetVector(_textureOverlayMaskStProperty, overlayMaskTextureSt);
                    PostProcessingManager.material.SetVector(_textureOverlayAnimProperty,overlayTextureAnim);
                    PostProcessingManager.material.SetInteger(_overlayTextureBlendModeID,
                        (int)overlayTextureBlendMode);
                }

                PostProcessingManager.overlayTextureIntensity = Mathf.Max(PostProcessingManager.overlayTextureIntensity,
                    overlayTextureIntensity);
            }

            if (flashToggle)
            {
                PostProcessingManager.flashInvertIntensity =
                    Mathf.Max(PostProcessingManager.flashInvertIntensity, flashInvertIntensity);
                PostProcessingManager.flashIntensity = Mathf.Max(PostProcessingManager.flashIntensity, flashIntensity);
                PostProcessingManager.flashContrast =
                    Mathf.Max(PostProcessingManager.flashContrast, flashContrast);
                PostProcessingManager.flashGradientRange = Mathf.Max(PostProcessingManager.flashGradientRange, flashGradientRange);

                if (flashTextureToggle)
                {
                    PostProcessingManager.flashDesaturateIntensity =
                        Mathf.Max(PostProcessingManager.flashDesaturateIntensity,
                            Mathf.Max(0f, flashDeSaturateIntensity));
                    PostProcessingManager.flashVec = new Vector4(flashVec.x, flashVec.y,
                        Mathf.Max(0f, flashVecZW.x), Mathf.Max(0f, flashVecZW.y));
                    PostProcessingManager.flashTextureMaskIntensity =
                        Mathf.Max(PostProcessingManager.flashTextureMaskIntensity,
                            Mathf.Max(0f, flashTextureMaskIntensity));
                    PostProcessingManager.flashTextureIntensity =
                        Mathf.Max(PostProcessingManager.flashTextureIntensity, flashTextureIntensity);
                    PostProcessingManager.flashTextureScaleOffset = flashTextureScaleOffset;
                }
                
                PostProcessingManager.flashColor = flashColor;
                PostProcessingManager.blackFlashColor = blackFlashColor;
            }

            if (radialBlurToggle)
            {
                PostProcessingManager.radialBlurFromDisturbanceMaskIntensity =
                    Mathf.Max(PostProcessingManager.radialBlurFromDisturbanceMaskIntensity, radialBlurFromDistort);
                PostProcessingManager.radialBlurIntensity =
                    Mathf.Max(PostProcessingManager.radialBlurIntensity, radialBlurIntensity);
                PostProcessingManager.radialBlurSampleCount = Mathf.Max(PostProcessingManager.radialBlurSampleCount,
                    radialBlurSampleCount);
                PostProcessingManager.radialBlurPos = Mathf.Max(PostProcessingManager.radialBlurPos, radialBlurPos);
                PostProcessingManager.radialBlurRange = Mathf.Max(PostProcessingManager.radialBlurRange, radialBlurRange);
            }

            if (vignetteToggle)
            {
                PostProcessingManager.vignetteIntensity =
                    Mathf.Max(PostProcessingManager.vignetteIntensity, vignetteIntensity);
                PostProcessingManager.vignetteRoundness = Mathf.Max(PostProcessingManager.vignetteRoundness, vignetteRoundness);
                PostProcessingManager.vignetteSmothness = Mathf.Max(PostProcessingManager.vignetteSmothness, vignetteSmothness);
                PostProcessingManager.vignetteFill = Mathf.Max(PostProcessingManager.vignetteFill, vignetteFill);
                if (index == PostProcessingManager.laseUpdateControllerIndex)
                {
                    PostProcessingManager.material.SetColor(_vignetteColorID,vignetteColor);
                }
            }


        }


        void EndController()
        {
            ClearToggles();
            _manager.EndController(this);
        }


    #if UNITY_EDITOR
        [UnityEditor.MenuItem("GameObject/创建NB后处理特效")]
        static void CreatMenu()
        {
            GameObject Effect = new GameObject();
            Effect.name = "NBPostprocessController";
            PostProcessingController controller = Effect.AddComponent<PostProcessingController>();

            UnityEditor.Selection.activeObject = Effect;
        }
        
        void ControllerEditorUpdate()
        {
            if (!Application.isPlaying)
            {
                Update();
            }
        }
    #endif
    }
}
