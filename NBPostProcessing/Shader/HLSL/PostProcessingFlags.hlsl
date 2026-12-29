#ifndef POST_PROCESSING_FLAGS
#define POST_PROCESSING_FLAGS


#if defined(CUSTOM_POSTPROCESS)
    uint _NBPostProcessFlags;
    #define FLAG_BIT_NB_POSTPROCESS_ON (1 << 0)
    #define FLAG_BIT_DISTORT_SPEED (1 << 1)
    #define FLAG_BIT_OVERLAYTEXTURE (1 << 2)
    #define FLAG_BIT_FLASH (1 << 3)
    #define FLAG_BIT_CHORATICABERRAT (1 << 4)
    #define FLAG_BIT_RADIALBLUR (1 << 5)
    #define FLAG_BIT_VIGNETTE (1 << 6)
    #define FLAG_BIT_OVERLAYTEXTURE_POLLARCOORD (1 << 7)
    #define FLAG_BIT_OVERLAYTEXTURE_MASKMAP (1 << 8)
    #define FLAG_BIT_POST_DISTORT_SCREEN_UV (1 << 9)
    // Bit 10/11 保留空洞：原 by-distort Flag 已废弃，为兼容旧材质请勿复用。
    #define FLAG_BIT_FLASHTEXTURE_POLLARCOORD (1 << 12)
    #define FLAG_BIT_FLASHTEXTURE (1 << 13)
    #define FLAG_BIT_UV_SHAKE (1 << 14)
    #define FLAG_BIT_FISH_EYE (1 << 16)



    bool CheckLocalFlags(uint bits)
    {
        return (_NBPostProcessFlags&bits) != 0;
    }
#endif

#endif
