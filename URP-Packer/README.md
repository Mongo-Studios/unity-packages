# URP Packer

Packs textures into a MetallicSmoothness map or a Mask Map, and creates URP Lit materials from a base map, normal map and mask map.

## Install

Needs Unity 6000.0 or newer. Package Manager → **+** → **Install package from git URL**:

```
https://github.com/Mongo-Studios/unity-packages.git?path=/URP-Packer
```

## Use

Right-click the textures in the Project window:

- **Pack Metallic Smoothness**: R = metallic, A = smoothness.
- **Pack Mask Map**: R = metallic, G = AO, B = detail mask, A = smoothness.
- **Create URP Lit Material**: from a base map, normal map and mask map.
