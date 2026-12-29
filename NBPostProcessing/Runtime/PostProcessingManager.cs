using System;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

#if CINIMACHINE_3_0
using Unity.Cinemachine;
#endif

namespace NBShader
{


    [ExecuteAlways]
    public class PostProcessingManager : MonoBehaviour
    {
        //单例实现
        private static PostProcessingManager _instance = null;

        public static PostProcessingManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = UnityObjectFindCompat.FindAny<PostProcessingManager>();
                    if (_instance == null)
                    {
                        GameObject singletonObj = new GameObject();
                        _instance = singletonObj.AddComponent<PostProcessingManager>();
                        singletonObj.name = "NBPostProcessManager";
                        if (Application.isPlaying)
                        {
                            DontDestroyOnLoad(singletonObj);
                        }
                        else
                        {
                            singletonObj.hideFlags = HideFlags.HideAndDontSave;//如果要调试可以去掉这个属性
                        }
                    }
                }

                return _instance;
            }
        }


        private void Awake()
        {
            if (_instance == null)
            {
                _instance = this;
            }
            else
            {
                DestroyImmediate(this);
            }
        }

        // [ReadOnly] public Volume volume;
        // private static VolumeProfile profile;
        // [ReadOnly]
        public static Material material
        {
            get { return NBPostProcess.NBPostProcessMaterial; }
        }

        public static NBPostProcessFlags flags = new NBPostProcessFlags();

        // public CinemachineBrain cameraBrain;
        // public CinemachineVirtualCamera currentVirtualCamera;
#if CINIMACHINE_3_0
        public CinemachineCamera currentVirtualCamera;
        private CinemachineBasicMultiChannelPerlin _perlin;
#endif

        public static void InitMat()
        {
            flags.SetMaterial(PostProcessingManager.material);
            if (_instance)
            {
                _instance.ResetEffect();
            }
        }

        private void OnEnable()
        {
#if UNITY_EDITOR
            if (_controllerIndexFlags > 0)
            {
                ReRegistEditorUpdate();
            }
            else
            {
                EditorApplication.update += EditorUpdate;
            }
            // 注册编辑器帧更新事件
#endif

            //重置Flag
            flags = new NBPostProcessFlags(material);
            flags.SetFlagBits(0);
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            // 注册编辑器帧更新事件
            EditorApplication.update -= EditorUpdate;
#endif
            ResetFishEye();
            _uvShakeController = null;
            if (_lastIsUVShake)
            {
                EndUVShake();
                _lastIsUVShake = false;
            }
            // 退出编辑器时 Renderer 的材质可能先于 Manager 销毁。
            if (flags.material)
                flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_NB_POSTPROCESS_ON);
        }


        //     [ShowInInspector]
        // #if UNITY_EDITOR
        //     [BinaryInt(8)]
        // #endif
        private int _controllerIndexFlags = 0;
        internal const int ControllerCapacity = 31;

        public static int laseUpdateControllerIndex;

        private int GetControllerIndex()
        {
            for (int i = 0; i < ControllerCapacity; i++)
            {
                if (((~_controllerIndexFlags) & (1 << i)) != 0)
                {
                    _controllerIndexFlags |= (1 << i);
                    laseUpdateControllerIndex = i;
                    return i;
                }
            }

            return 32;
        }

        private void ReleaseControllerIndex(int index)
        {
            _controllerIndexFlags &= ~(1 << index);
        }

        private int CountBit(int bit)
        {
            int count = 0;
            while (bit > 0)
            {
                bit = bit & (bit - 1);
                count++;
            }

            return count;
        }

        //每次Controller触发Play都会触发Init
        public void InitController(PostProcessingController controller)
        {
#if CINIMACHINE_3_0
            if (controller.cinemachineCamera != null)
            {
                currentVirtualCamera = controller.cinemachineCamera;
                _perlin = currentVirtualCamera.gameObject.GetComponent<CinemachineBasicMultiChannelPerlin>();
            }
#endif

            controller.SetIndex(GetControllerIndex());
        }

        public void EndController(PostProcessingController controller)
        {
#if CINIMACHINE_3_0
            if (currentVirtualCamera == controller.cinemachineCamera)
            {
                currentVirtualCamera = null;
                _perlin = null;
            }
#endif

            if (controller.index < ControllerCapacity)
                ReleaseControllerIndex(controller.index);
            controller.SetIndex(32); //设置32为关闭index
        }

        private void EffectUpdater(Action initEffect, Action updateEffect, Action endEffect, ref bool lastIsEffect,
            int effectToggles)
        {
            if (effectToggles > 0)
            {
                if (!lastIsEffect)
                {
                    initEffect();
                }

                updateEffect();
                lastIsEffect = true;
            }
            else
            {
                if (lastIsEffect)
                {
                    endEffect();
                    lastIsEffect = false;
                }
            }


        }

        private bool isFirstUpdate = true;

        private void ResetEffect()
        {
            ResetFishEye();
            _uvShakeController = null;
            if (_lastIsUVShake)
            {
                EndUVShake();
                _lastIsUVShake = false;
            }

            if (_lastIsChromaticAberration)
            {
                EndChromaticAberration();
                _lastIsChromaticAberration = false;
            }

            if (_lastIsRadialBlur)
            {
                EndRadialBlur();
                _lastIsRadialBlur = false;
            }

            if (_lastIsDistortSpeed)
            {
                EndDistortSpeed();
                _lastIsDistortSpeed = false;
            }

#if CINIMACHINE_3_0
            if (_lastIsCameraShake)
            {
                EndCameraShake();
                _lastIsCameraShake = false;
            }
#endif

            if (_lastIsOverlayTexture)
            {
                EndOverlayTexture();
                _lastIsOverlayTexture = false;
            }

            if (_lastIsFlash)
            {
                EndFlash();
                _lastIsFlash = false;
            }

            if (_lastIsVignette)
            {
                EndVignette();
                _lastIsVignette = false;
            }
        }

        private void LateUpdate() //晚于所有脚本触发。
        {
            if (isFirstUpdate || !material)
            {
                isFirstUpdate = false;
                _uvShakeController = null;
                _fishEyeController = null;
                return;
            }
            /*
    #if UNITY_EDITOR
            if (flags.GetMaterial() != PostProcessingManager.material)
            {
                flags.SetMaterial(PostProcessingManager.material);
            }
    #endif
            */

            if (_controllerIndexFlags == 0)
            {
                ResetEffect();
                flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_NB_POSTPROCESS_ON);
                return;
            }

            EffectUpdater(InitChromaticAberration, UpdateChromaticAberration, EndChromaticAberration,
                ref _lastIsChromaticAberration, chromaticAberrationToggles);
            EffectUpdater(InitDistortSpeed, UpdateDistortSpeed, EndDistortSpeed, ref _lastIsDistortSpeed,
                distortSpeedToggles);
            EffectUpdater(InitRadialBlur, UpdateRadialBlur, EndRadialBlur, ref _lastIsRadialBlur, radialBlurToggles);
            UpdateDisturbanceMaskEffectIntensity();

            material.SetVector(_customScreenCenterProperty,
                new Vector4(customScreenCenterPos.x, customScreenCenterPos.y, 0, 0));

#if CINIMACHINE_3_0
            EffectUpdater(() => { }, UpdateCameraShake, EndCameraShake, ref _lastIsCameraShake, cameraShakeToggles);
#endif
            EffectUpdater(InitOverlayTexture, UpdateOverlayTexture, EndOverlayTexture, ref _lastIsOverlayTexture,
                overlayTextureToggles);
            EffectUpdater(InitFlash, UpdateFlash, EndFlash, ref _lastIsFlash, flashToggles);
            EffectUpdater(InitVignette, UpdateVignette, EndVignette, ref _lastIsVignette, vignetteToggles);

            // 勾选位供 Inspector 查看。只有本帧提交且仍有效的震动才参与全屏合成。
            int effectiveUVShake = _uvShakeController && _uvShakeController.isActiveAndEnabled &&
                                   _uvShakeController.EffectiveUVShakeIntensity > 0f
                ? uvShakeToggles & (1 << _uvShakeController.index) : 0;
            EffectUpdater(InitUVShake, UpdateUVShake, EndUVShake, ref _lastIsUVShake, effectiveUVShake);
            _uvShakeController = null;

            // 勾选位保留给 Inspector，强度或半径归零时不单独开启合成。
            int effectiveFishEye = _fishEyeController && _fishEyeController.isActiveAndEnabled &&
                                   _fishEyeController.index < ControllerCapacity &&
                                   Mathf.Abs(_fishEyeController.EffectiveFishEyeIntensity) > 0f
                ? fishEyeToggles & (1 << _fishEyeController.index) : 0;
            if (effectiveFishEye != 0 || _lastIsFishEye)
            {
                // 沿用 EffectUpdater，首次启用后复用委托，避免逐帧分配。
                EffectUpdater(_initFishEye ??= InitFishEye, _updateFishEye ??= UpdateFishEye,
                    _endFishEye ??= EndFishEye, ref _lastIsFishEye, effectiveFishEye);
            }
            _fishEyeController = null;

            bool hasEffect =
            (
                effectiveUVShake |
                effectiveFishEye |
                chromaticAberrationToggles |
                distortSpeedToggles |
#if CINIMACHINE_3_0
                cameraShakeToggles |
#endif
                radialBlurToggles |
                overlayTextureToggles |
                flashToggles |
                vignetteToggles
            ) > 0;

            if (hasEffect)
            {
                flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_NB_POSTPROCESS_ON);
            }
            else
            {
                flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_NB_POSTPROCESS_ON);
            }
        }


        private readonly int _customScreenCenterProperty = Shader.PropertyToID("_CustomScreenCenter");
        private readonly int _disturbanceMaskEffectIntensityProperty =
            Shader.PropertyToID("_DisturbanceMaskEffectIntensity");
        public static Vector2 customScreenCenterPos = new Vector2(0.5f, 0.5f);

        public static float caFromDisturbanceMaskIntensity = 0f;
        public static float radialBlurFromDisturbanceMaskIntensity = 0f;

        private void UpdateDisturbanceMaskEffectIntensity()
        {
            material.SetVector(_disturbanceMaskEffectIntensityProperty,
                new Vector4(Mathf.Max(0f, caFromDisturbanceMaskIntensity),
                    Mathf.Max(0f, radialBlurFromDisturbanceMaskIntensity), 0f, 0f));
            caFromDisturbanceMaskIntensity = 0f;
            radialBlurFromDisturbanceMaskIntensity = 0f;
        }




        #region 色散

        //色散相关
        // private ChromaticAberration chromaticAberrationComp;
        // private bool preserveChromaticAberrationActive;
        // private float preserveChromaticAberrationIntensity;
        private bool _lastIsChromaticAberration = false;
        private readonly int _chromaticAberrationVecProperty = Shader.PropertyToID("_ChromaticAberrationVec");

        public static int chromaticAberrationToggles = 0;

        public static float chromaticAberrationIntensity = 0;
        public static float chromaticAberrationPos = 0;
        public static float chromaticAberrationRange = 0;

        private void InitChromaticAberration()
        {
            // Debug.Log("InitCA");
            flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_CHORATICABERRAT);
        }

        private void UpdateChromaticAberration()
        {
            material.SetVector(_chromaticAberrationVecProperty,
                new Vector4(chromaticAberrationIntensity, chromaticAberrationPos, chromaticAberrationRange));
            chromaticAberrationIntensity = 0; //等待下一次update
            chromaticAberrationPos = 0; //等待下一次update
            chromaticAberrationRange = 0; //等待下一次update
        }

        private void EndChromaticAberration()
        {
            // Debug.Log("EndCA");
            flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_CHORATICABERRAT);
        }

        #endregion

        #region 径向速度扭曲

        //径向速度扭曲相关
        private readonly int _distortVecProperty = Shader.PropertyToID("_SpeedDistortVec");
        private readonly int _distortVec2Property = Shader.PropertyToID("_SpeedDistortVec2");
        private bool _lastIsDistortSpeed = false;

        public static bool isDistortScreenUVMode;

        private bool _lastIsDistortScreenUVMode;

        //     [ShowInInspector]
        //     [LabelText("径向扭曲开关")]
        // #if UNITY_EDITOR
        //     [BinaryInt(8)]
        // #endif
        public static int distortSpeedToggles;

        public static Texture2D distortTexture2D;

        public static float distortSpeedIntensity = 0;
        public static float distortSpeedPosition = 0;
        public static float distortSpeedRange = 0;
        public static float distortSpeedMoveSpeedX = 0;
        public static float distortSpeedMoveSpeedY = 0;
        public static float distortTextureMidValue = 0;

        private void InitDistortSpeed()
        {
            flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_DISTORT_SPEED);
        }

        private void UpdateDistortSpeed()
        {
            if (_lastIsDistortScreenUVMode != isDistortScreenUVMode)
            {
                if (isDistortScreenUVMode)
                {
                    flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_POST_DISTORT_SCREEN_UV);
                }
                else
                {
                    flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_POST_DISTORT_SCREEN_UV);
                }

                _lastIsDistortScreenUVMode = isDistortScreenUVMode;
            }

            Vector4 distortVec = new Vector4(distortSpeedIntensity, distortSpeedPosition, distortSpeedRange,
                distortTextureMidValue);
            Vector4 distortVec2 = new Vector4(distortSpeedMoveSpeedX, distortSpeedMoveSpeedY, 0, 0);
            material.SetVector(_distortVecProperty, distortVec);
            material.SetVector(_distortVec2Property, distortVec2);
            distortSpeedIntensity = 0;
            distortSpeedPosition = 0;
            distortSpeedRange = 0;
            distortSpeedMoveSpeedX = 0;
            distortSpeedMoveSpeedY = 0;
        }

        private void EndDistortSpeed()
        {
            flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_DISTORT_SPEED);
        }

        #endregion

        #region 局部鱼眼

        private static readonly int FishEyeId = Shader.PropertyToID("_FishEye");
        private static readonly int FishEyeShapeId = Shader.PropertyToID("_FishEyeShape");
        public static int fishEyeToggles;
        private bool _lastIsFishEye;
        private PostProcessingController _fishEyeController;
        private Action _initFishEye, _updateFishEye, _endFishEye;

        internal void SubmitFishEye(PostProcessingController controller)
        {
            // 按绝对值选整组，保留符号和各自的中心。同强度时固定使用较小槽位。
            float strength = Mathf.Abs(controller.EffectiveFishEyeIntensity);
            if (!(strength > 0f)) return;

            float best = _fishEyeController && _fishEyeController.isActiveAndEnabled
                ? Mathf.Abs(_fishEyeController.EffectiveFishEyeIntensity) : 0f;
            if (strength > best || (strength == best && controller.index < _fishEyeController.index))
                _fishEyeController = controller;
        }

        private void InitFishEye()
        {
            flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_FISH_EYE);
        }

        private void UpdateFishEye()
        {
            var winner = _fishEyeController;
            Vector2 center = winner.customScreenCenterPos;
            material.SetVector(FishEyeId, new Vector4(center.x, center.y,
                1f / Mathf.Clamp(winner.fishEyeRadius, 1e-5f, 2f), winner.EffectiveFishEyeIntensity));
            material.SetVector(FishEyeShapeId, new Vector4(Mathf.Clamp(winner.fishEyePower, 1f, 8f),
                Mathf.Clamp01(winner.fishEyeFeather), 0f, 0f));
        }

        private void EndFishEye()
        {
            if (flags.material)
                flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_FISH_EYE);
        }

        private void ResetFishEye()
        {
            _fishEyeController = null;
            if (!_lastIsFishEye) return;
            EndFishEye();
            _lastIsFishEye = false;
        }

        #endregion

        #region 径向模糊

        // [ShowInInspector]
        // [LabelText("径向模糊开关")]
        // #if UNITY_EDITOR
        //     [BinaryInt(8)]
        // #endif
        public static int radialBlurToggles = 0;
        private readonly int _radialBlurVecProperty = Shader.PropertyToID("_RadialBlurVec");
        public static float radialBlurIntensity = 0;
        public static float radialBlurPos = 0;
        public static float radialBlurRange = 0;
        public static int radialBlurSampleCount = 4;
        private bool _lastIsRadialBlur = false;

        private void InitRadialBlur()
        {
            // Debug.Log("InitRB");
            flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_RADIALBLUR);
        }

        private void UpdateRadialBlur()
        {
            Vector4 radialBlurVec = new Vector4(radialBlurIntensity * 0.1f / radialBlurSampleCount, radialBlurPos,
                radialBlurRange, radialBlurSampleCount);
            material.SetVector(_radialBlurVecProperty, radialBlurVec);
            radialBlurIntensity = 0;
            radialBlurSampleCount = 0;
            radialBlurPos = 0;
            radialBlurRange = 0;
        }

        private void EndRadialBlur()
        {
            // Debug.Log("EndRB");
            flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_RADIALBLUR);
        }

        #endregion

        #region 画面震动

        private static readonly int UVShakeTransform = Shader.PropertyToID("_UVShakeTransform");
        private static readonly int UVShakePivot = Shader.PropertyToID("_UVShakePivot");
        public static int uvShakeToggles;
        private bool _lastIsUVShake;
        private PostProcessingController _uvShakeController;

        internal void SubmitUVShake(PostProcessingController controller)
        {
            float strength = controller.EffectiveUVShakeIntensity;
            if (!(strength > 0f)) return;

            // 同强度优先较小的注册槽位，结果不受 Update 调用顺序影响。
            float best = _uvShakeController && _uvShakeController.isActiveAndEnabled
                ? _uvShakeController.EffectiveUVShakeIntensity : 0f;
            if (strength > best || (strength == best && controller.index < _uvShakeController.index))
                _uvShakeController = controller;
        }

        private void InitUVShake()
        {
            flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_UV_SHAKE);
        }

        private void UpdateUVShake()
        {
            var winner = _uvShakeController;
            float strength = winner.EffectiveUVShakeIntensity;
            double seconds = winner.uvShakeManualTime ? winner.uvShakeTime : Time.timeAsDouble;
#if UNITY_EDITOR
            if (!Application.isPlaying && !winner.uvShakeManualTime)
            {
                seconds = EditorApplication.timeSinceStartup;
            }
#endif
            // 副频为主频的百分数倍，每 100 周期重复。先用 double 取余再转 float，长时间播放不丢精度。
            float phase = (float)(seconds * Mathf.Min(winner.uvShakeFrequency, 30f) % 100.0 * (2.0 * Math.PI));
            float x = 0.77f * Mathf.Cos(phase) + 0.23f * Mathf.Cos(phase * 2.37f);
            float y = 0.74f * Mathf.Sin(phase * 1.31f) + 0.26f * Mathf.Sin(phase * 2.09f);
            float angle = Mathf.Cos(phase * 0.91f) * Mathf.Clamp(winner.uvShakeRotation, 0f, 10f) * strength * Mathf.Deg2Rad;
            Vector2 amplitude = winner.uvShakeAmplitude;
            Vector2 pivot = winner.customScreenCenterPos;
            material.SetVector(UVShakeTransform, new Vector4(
                x * Mathf.Clamp(amplitude.x, -20f, 20f) * strength * 0.01f,
                y * Mathf.Clamp(amplitude.y, -20f, 20f) * strength * 0.01f,
                Mathf.Sin(angle), Mathf.Cos(angle)));
            material.SetVector(UVShakePivot, new Vector4(pivot.x, pivot.y, 0f, 0f));
        }

        private void EndUVShake()
        {
            if (flags.material)
                flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_UV_SHAKE);
        }

        #endregion

        #region 震屏

#if CINIMACHINE_3_0

        public static int cameraShakeToggles = 0;


        private bool _lastIsCameraShake = false;
        public static float cameraShakeIntensity = 0;

        private void UpdateCameraShake()
        {
            if (_perlin)
            {
                _perlin.AmplitudeGain = cameraShakeIntensity;
            }

            cameraShakeIntensity = 0;
            // #if UNITY_EDITOR
            if (currentVirtualCamera)
            {
                CinemachineCore.SoloCamera = currentVirtualCamera;
            }
            // #endif
            // Debug.Log(_perlin.m_AmplitudeGain);
        }

        private void EndCameraShake()
        {
            if (_perlin)
            {
                _perlin.AmplitudeGain = 0;
            }

            CinemachineCore.SoloCamera = null;
        }
#endif

        #endregion

        #region 肌理叠加

        //肌理图
        //注意，肌理图就是硬切，只有intensity可以做差值。
        //     [ShowInInspector]
        //     [LabelText("肌理开关")]
        // #if UNITY_EDITOR
        //     [BinaryInt(8)]
        // #endif
        public static int overlayTextureToggles = 0;

        private bool _lastIsOverlayTexture = false;

        public static float overlayTextureIntensity = 0;

        private readonly int _overlayTextureProperty = Shader.PropertyToID("_TextureOverlay");
        private readonly int _overlayTextureStProperty = Shader.PropertyToID("_TextureOverlay_ST");
        private readonly int _overlayTextureIntensityProperty = Shader.PropertyToID("_TextureOverlayIntensity");

        private void InitOverlayTexture()
        {
            flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_OVERLAYTEXTURE);
        }

        private void UpdateOverlayTexture()
        {
            material.SetFloat(_overlayTextureIntensityProperty, overlayTextureIntensity);
            overlayTextureIntensity = 0;
        }

        private void EndOverlayTexture()
        {
            flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_OVERLAYTEXTURE);
        }

        #endregion

        #region 黑白闪

        //     [ShowInInspector]
        //     [LabelText("黑白闪开关")]
        // #if UNITY_EDITOR
        //     [BinaryInt(8)]
        // #endif
        public static int flashToggles = 0;
        public static int flashTextureToggles = 0;

        private bool _lastIsFlash = false;

        public static float flashDesaturateIntensity = 0;
        public static float flashGradientRange = 0;
        public static Vector4 flashTextureScaleOffset = new Vector4(1,1,0,0);
        // xy：纹理偏移速度；z：遮罩过渡位置；w：遮罩过渡范围。
        public static Vector4 flashVec = Vector4.zero;
        public static float flashTextureMaskIntensity = 1f;
        public static float flashTextureIntensity = 0.5f;
        public static float flashIntensity = 1;

        public static float flashInvertIntensity = 0;

        public static float flashContrast = 0;

        public static Color flashColor = Color.black;
        public static Color blackFlashColor = Color.white;

        private readonly int _flashIntensityProperty = Shader.PropertyToID("_FlashIntensity");
        private readonly int _flashDesaturateProperty = Shader.PropertyToID("_DeSaturateIntensity");
        private readonly int _flashInvertProperty = Shader.PropertyToID("_InvertIntensity");
        private readonly int _flashContrastProperty = Shader.PropertyToID("_Contrast");
        private readonly int _flashColorProperty = Shader.PropertyToID("_FlashColor");
        private readonly int _blackFlashColorProperty = Shader.PropertyToID("_BlackFlashColor");
        private readonly int _flashGradientRangeProp = Shader.PropertyToID("_FlashGradientRange");
        private readonly int _flashTextureScaleOffsetProp = Shader.PropertyToID("_FlashTexture_ST");
        private readonly int _flashVecProp = Shader.PropertyToID("_FlashVec");
        private readonly int _flashTextureMaskIntensityProp = Shader.PropertyToID("_FlashTextureMaskIntensity");
        private readonly int _flashTextureIntensityProp = Shader.PropertyToID("_FlashTextureIntensity");

        private void InitFlash()
        {
            flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_FLASH);
        }

        private void UpdateFlash()
        {
            if (flashTextureToggles > 0)
            {
                flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_FLASHTEXTURE);
            }
            else
            {
                flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_FLASHTEXTURE);
            }

            material.SetFloat(_flashDesaturateProperty, flashDesaturateIntensity);
            material.SetFloat(_flashInvertProperty, flashInvertIntensity);
            material.SetFloat(_flashContrastProperty, flashContrast);
            material.SetColor(_flashColorProperty, flashColor);
            material.SetColor(_blackFlashColorProperty, blackFlashColor);
            material.SetFloat(_flashGradientRangeProp, flashGradientRange);
            material.SetVector(_flashTextureScaleOffsetProp, flashTextureScaleOffset);
            material.SetVector(_flashVecProp, flashVec);
            material.SetFloat(_flashTextureMaskIntensityProp, flashTextureMaskIntensity);
            material.SetFloat(_flashTextureIntensityProp, flashTextureIntensity);
            material.SetFloat(_flashIntensityProperty, flashIntensity);
            
            flashDesaturateIntensity = 0;
            flashInvertIntensity = 0;
            flashContrast = 0;
            flashColor = Color.black;
            blackFlashColor = Color.white;
            flashGradientRange = 0;
            flashTextureScaleOffset = Vector4.zero;
            flashVec = Vector4.zero;
            flashTextureMaskIntensity = 0;
            flashTextureIntensity = 0;
            flashIntensity = 0;
        }

        private void EndFlash()
        {
            flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_FLASH);
            flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_FLASHTEXTURE);
        }

        #endregion

        #region 暗角

        //     [ShowInInspector]
        //     [LabelText("暗角开关")]
        // #if UNITY_EDITOR
        //     [BinaryInt(8)]
        // #endif
        public static int vignetteToggles = 0;

        private bool _lastIsVignette;

        public static float vignetteIntensity = 0f;
        public static float vignetteRoundness = 0f;
        public static float vignetteSmothness = 0f;
        public static float vignetteFill = 0f;

        private readonly int _vignetteVecProperty = Shader.PropertyToID("_VignetteVec");

        private void InitVignette()
        {
            flags.SetFlagBits(NBPostProcessFlags.FLAG_BIT_VIGNETTE);
        }


        private void UpdateVignette()
        {
            Vector4 vignetteVec = new Vector4(vignetteIntensity, vignetteRoundness, vignetteSmothness, vignetteFill);
            material.SetVector(_vignetteVecProperty, vignetteVec);
            vignetteIntensity = 0;
            vignetteRoundness = 0;
            vignetteSmothness = 0;
            vignetteFill = 0;
        }

        private void EndVignette()
        {
            flags.ClearFlagBits(NBPostProcessFlags.FLAG_BIT_VIGNETTE);
        }


        #endregion


#if UNITY_EDITOR
        void EditorUpdate()
        {
            if (!Application.isPlaying)
            {
                LateUpdate(); //每帧Update会导致SceneView闪
            }
        }

        public void ReRegistEditorUpdate()
        {
            EditorApplication.update -= EditorUpdate;
            EditorApplication.update += EditorUpdate;
        }
#endif

    }
}


