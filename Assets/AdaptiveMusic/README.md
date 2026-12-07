# Adaptif Müzik Denemesi (iMUSE tarzı)

Oyuncunun bulunduğu bölgeye göre değişen dinamik müzik sistemi. İlham kaynağı:
*Monkey Island 2: LeChuck's Revenge* oyunundaki **iMUSE** sistemi. Bu sistemde
oyuncu bir mekândan diğerine geçtiğinde müzik kesilmez, uygun bir anda yeni
parçaya bağlanır.

## Hızlı başlangıç

1. Unity'de **Tools > Adaptif Müzik > Demo Sahnesini Kur** menüsüne tıkla.
2. Açılan `AdaptiveMusicDemo` sahnesinde **Play**'e bas.
3. **WASD / ok tuşları** ile yürü, **Shift** ile koş, **F1** ile debug panelini aç/kapat.

Harita soldan sağa 4 bölgeden oluşur. Bölgeler kapılı duvarlarla ayrılmıştır:

| Geçiş | Teknik | Ne duyulur? |
|---|---|---|
| A Kasaba ↔ B Liman | **(a) Crossfade** (2.5 sn) | Kasaba müziği kısılırken Liman müziği açılır. |
| B Liman ↔ C Orman Girişi | **(b) Ritme bağlı** (sonraki ölçü) | Kapıdan geçince müzik hemen değişmez. Liman parçasının **bir sonraki ölçü başında** Orman parçası başlar. Panelde "Bekleyen geçiş: 1.23 sn" yazar. |
| C Orman Girişi ↔ D Derin Orman | **(c) Katmanlı** (2 sn) | Parça değişmez, aynı parça devam eder. C'de sadece *Bas + Pad* çalar, D'de *Davul + Melodi* katmanları da açılır. |

Kurallar iki yönde de geçerlidir (D → C'de katmanlar kapanır, C → B'de yine ölçü başında geçilir).
Kuralı olmayan bir geçiş olursa yöneticideki varsayılan geçiş (crossfade) kullanılır.

## Mimari

```
MusicZone (trigger)  --OnTriggerEnter/Exit-->  AdaptiveMusicManager
                                                  |  hangi bölgedeyim? (öncelik + en son girilen)
                                                  |  hangi kural? (from -> to)
                                                  v
                                   MusicDeck x3  (her biri katman sayısı kadar AudioSource)
```

| Dosya | Görev |
|---|---|
| `Scripts/MusicCue.cs` | Müzik parçası (ScriptableObject): katmanlar (stem), BPM, ölçü. *Create > Adaptif Müzik > Music Cue* ile yenisi oluşturulur. |
| `Scripts/MusicZone.cs` | Trigger bölge: hangi cue çalsın, hangi katmanlar açık olsun, öncelik. |
| `Scripts/MusicTransition.cs` | Geçiş tipleri ve `from → to` kuralları. |
| `Scripts/MusicDeck.cs` | Bir "kanal": AudioSource grubu, seviye ve katman fade'leri, ölçü/vuruş hesabı. |
| `Scripts/AdaptiveMusicManager.cs` | Sistemin beyni: bölge takibi, kural seçimi, üç geçiş tekniği. |
| `Scripts/MusicDebugOverlay.cs` | Ekrandaki debug paneli (F1). |
| `Scripts/IsometricPlayerController.cs` | Kameraya göre WASD hareketi (CharacterController). |
| `Scripts/IsometricCameraFollow.cs` | Yukarıdan, izometrik açıyla takip eden kamera (ortografik/perspektif). |
| `Editor/AdaptiveMusicDemoBuilder.cs` | Demo sahnesini otomatik kuran menü. |
| `Editor/AdaptiveMusicAudioPostprocessor.cs` | Müzik dosyalarına uygun import ayarı (Decompress On Load, PCM). |

### Teknik notlar (ders için)

- **Zamanlama `AudioSettings.dspTime` ile yapılır.** `Time.time` yerine ses motorunun
  kendi saati kullanılır ve parçalar `AudioSource.PlayScheduled()` ile başlatılır. Böylece
  katmanlar örnek-doğruluğunda senkron başlar ve ritme bağlı geçiş tam ölçü başına denk gelir.
- **Ritme bağlı geçiş hesabı:**
  `sonrakiÖlçü = başlangıç + ceil((şimdi + pay − başlangıç) / ölçüSüresi) × ölçüSüresi`,
  `ölçüSüresi = 60 / BPM × ölçüdekiVuruş`.
  Döngüler tam ölçü sayısı uzunluğunda olduğu için ölçü ızgarası döngü boyunca kaymaz.
- **Crossfade eşit güç (equal-power) eğrisiyle yapılır** (`sin(x·π/2)`). İki farklı parça
  karışırken ortada ses seviyesi düşmez.
- **3 kanal** var: aktif kanal, sönmekte olan kanal ve ölçü başını bekleyen kanal. Ritme bağlı
  geçiş beklerken oyuncu geri dönerse plan iptal edilir ve eski parça kesintisiz devam eder.
  Crossfade sırasında geri dönülürse sönmekte olan parça yeniden açılır.
- Katmanlı geçiş yalnızca **aynı cue** paylaşan bölgeler arasında anlamlıdır. Farklı parçalar
  için kural "Layered" seçilmişse sistem otomatik olarak crossfade yapar ve bunu panelde not eder.

## Kendi müziğini koymak

1. Ses dosyalarını `Assets/AdaptiveMusic/Audio/` klasörüne at.
2. *Create > Adaptif Müzik > Music Cue* ile cue oluştur, klipleri `layers` listesine sürükle,
   **BPM** ve **Beats Per Bar** değerlerini gir.
3. Sahnedeki `Bolge_X` objesinin `MusicZone > Cue` alanına bu cue'yu ver.

Döngülerin **tam ölçü sayısı** uzunluğunda olması gerekir (ör. 120 BPM, 4/4, 8 ölçü = 16.000 sn).
Katmanlı parçalarda tüm katmanlar **birebir aynı uzunlukta** olmalıdır. Uymazsa `MusicCue`
Console'a uyarı yazar.

Yer tutucu müzikler Python ile sentezlenmiştir (A: 90 BPM, B: 120 BPM, Orman: 100 BPM, 4 katman).
