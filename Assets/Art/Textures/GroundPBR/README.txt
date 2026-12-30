Ground PBR Dokuları Klasörü (Assets/Art/Textures/GroundPBR/)
================================================================

Bu klasöre seamless (tileable) PBR zemin dokularınızı atıp Unity üst menüden:
  Tools -> The Last Harvest -> Auto-Assign Ground PBR Textures
seçeneğine tıklayın. Araç import ayarlarını (Repeat, Aniso 8, NormalMap, Roughness sRGB=false)
otomatik yapıp 3 zemin materyaline bağlar:
  - Assets/Art/Materials/M_FarmGround_StoryBlend.mat
  - Assets/Resources/Environment/M_TownGround_StoryBlend.mat
  - Assets/Art/Materials/M_IslandGroundBlend.mat

Desteklenen dosya adı anahtar kelimeleri:
  Katmanlar:
    - DrySoil   (ör. dry, soil, cracked, drysoil)
    - DirtPath  (ör. path, dirt, gravel, dirtpath)
    - Moss      (ör. moss, sprout, lichen)
    - LushGrass (ör. grass, lawn, meadow, lushgrass)
    - Stone     (ör. stone, rock, cobble, cliff)
    - Sand      (ör. sand, beach, shore)

  Harita türleri:
    - Albedo / BaseColor: albedo, color, basecolor, diffuse, _d, _c
    - Normal:             normal, norm, bump, _n, _nrm
    - Roughness:          roughness, rough, _r, _rgh

Örnek dosya adları:
  DrySoil_Albedo.png, DrySoil_Normal.png, DrySoil_Roughness.png
  DirtPath_Albedo.png, DirtPath_Normal.png, DirtPath_Roughness.png
  Moss_Albedo.png, Moss_Normal.png, Moss_Roughness.png
  LushGrass_Albedo.png, LushGrass_Normal.png, LushGrass_Roughness.png
  Stone_Albedo.png, Stone_Normal.png, Stone_Roughness.png
  Sand_Albedo.png, Sand_Normal.png, Sand_Roughness.png
