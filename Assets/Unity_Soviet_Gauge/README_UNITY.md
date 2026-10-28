# Pakiet Manometru Radzieckiego dla Unity (URP / Built-in / VR)

Gotowy zestaw assetów 3D przygotowany na bazie modelu `textured_00001_.glb` oraz generatora proceduralnego, zoptymalizowany pod silnik gier **Unity 2022 / 2023 / 6** ze szczególnym uwzględnieniem wymagań gogli VR (**Meta Quest 2/3 / PC VR**) w projekcie sterowni reaktora.

---

## 📁 Zawartość paczki (`Unity_Soviet_Gauge`)

```
Unity_Soviet_Gauge/
├── Models/
│   ├── Gauge_Soviet_Pressure_LOD0.fbx        # Wysoka jakość (~10k trójkątów) – idealny na zbliżenia w VR
│   ├── Gauge_Soviet_Pressure_LOD1.fbx        # Standard game-ready (~3.6k trójkątów) – optymalny balans
│   ├── Gauge_Soviet_Pressure_LOD2.fbx        # Low-poly (~1.5k trójkątów) – do tła / dalszych paneli
│   ├── Gauge_Soviet_Pressure_Interactive.fbx # Wersja modułowa z OSOBNĄ WSKAZÓWKĄ (Needle) do animacji
│   ├── Gauge_Soviet_Pressure_Complete.blend  # Plik źródłowy Blendera z pełną sceną i hierarchią
│   └── textured_00001_unity_optimized.glb    # Zoptymalizowany plik GLB (skala 20 cm, pivot na ścianie)
│
├── Textures/
│   ├── Gauge_AI_BaseColor.png                # Albedo / Base Map z modelu ComfyUI (2048x2048, sRGB)
│   ├── Gauge_AI_MetallicSmoothness.png        # Spakowana mapa Unity (R=Metallic, A=Smoothness) dla AI
│   ├── Gauge_PBR_BaseColor.png               # Czysta wypalona tekstura PBR Albedo
│   ├── Gauge_PBR_Normal.png                  # Mapa normalnych Tangent-Space (DirectX/OpenGL compatible)
│   ├── Gauge_PBR_MetallicSmoothness.png      # Spakowana mapa Unity (R=Metallic, G=AO, A=Smoothness)
│   ├── Gauge_PBR_Roughness.png               # Osobna mapa chropowatości (Roughness)
│   └── Gauge_PBR_Metallic.png                # Osobna mapa metaliczności (Metallic)
│
└── Scripts/
    ├── AnalogGaugeController.cs              # Skrypt C# sterujący ruchem wskazówki, drżeniem i zacinaniem
    └── VRGaugeTapReceiver.cs                 # Skrypt C# do uderzania ręką w szybkę (odwieszanie igły w VR)
```

---

## ⚙️ Wymiary i Pivot (Układ Współrzędnych)

1. **Rzeczywista skala 1:1**:
   - Oryginalny plik `textured_00001_.glb` miał średnicę prawie **1 metra** (0.975 m).
   - Wszystkie wyeksportowane modele zostały przeskalowane do **0.20 m (20 cm) średnicy** oraz **5.5 cm głębokości** (zgodnie ze standardem radzieckich manometrów przemysłowych z lat 80., takich jak MT-4, MTI-160).
   - W Unity `Transform.localScale = (1, 1, 1)`.

2. **Punkt zaczepienia (Pivot / Origin)**:
   - Został przesunięty dokładnie na **tylną płaszczyznę montażową obudowy** ($Z = 0$ / $Y = 0$).
   - Po przeciągnięciu prefabu na pulpit w Unity, manometr idealnie przylega do ściany panelu (flush mount) bez zapadania się w głąb stołu.

3. **Oś obrotu wskazówki (Needle Pivot)**:
   - W modelu `Gauge_Soviet_Pressure_Interactive.fbx`, obiekt `Gauge_Needle` ma punkt obrotu ustawiony w **geometrycznym środku osi obrotu** ($0, 0, 0$).
   - Wskazówka obraca się w osi $Z$ (Vector3.forward) w zakresie od $-135^\circ$ ($0\text{ kgf/cm}^2$) do $+135^\circ$ ($160\text{ kgf/cm}^2$).

---

## 🎨 Konfiguracja Tekstur w Unity (URP Lit / Standard)

Po zaimportowaniu folderu `Textures` do Assets w Unity, ustaw parametry importu w **Inspektorze**:

| Tekstura | Texture Type | sRGB (Color Texture) | Alpha Source | Uwagi |
| :--- | :--- | :--- | :--- | :--- |
| `Gauge_AI_BaseColor.png` | **Default** | **Zaznaczone (TAK)** | None | Wepnij w pole *Base Map* materiału |
| `Gauge_AI_MetallicSmoothness.png` | **Default** | **ODZNACZONE (NIE - Linear)** | Input Texture Alpha | Wepnij w *Metallic Map*. W URP ustaw *Smoothness Source = Metallic Alpha* |
| `Gauge_PBR_Normal.png` | **Normal map** | - | - | Zaznacz *Create from Grayscale: NIE*. Wepnij w *Normal Map* |
| `Gauge_PBR_MetallicSmoothness.png` | **Default** | **ODZNACZONE (NIE - Linear)** | Input Texture Alpha | R = Metallic, G = AO, A = Smoothness (1 - Roughness) |

> [!IMPORTANT]
> **Dlaczego konwersja Metallic-Smoothness jest krytyczna w Unity?**  
> Format GLB przechowuje Roughness w kanale zielonym (G), a Metallic w niebieskim (B). Unity URP/Standard oczekuje Smoothness ($1 - \text{Roughness}$) w kanale **Alpha (A)** oraz Metallic w kanale **Czerwonym (R)**. Wygenerowane mapy `Gauge_*_MetallicSmoothness.png` są już poprawnie spakowane w kanałach RGBA dla Unity.

---

## 🚀 Konfiguracja Modelu Interaktywnego w Scenie

1. Przeciągnij `Gauge_Soviet_Pressure_Interactive.fbx` do hierarchii sceny.
2. Na główny obiekt dodaj komponent `AnalogGaugeController.cs`.
3. Skrypt automatycznie znajdzie podobiekt `Gauge_Needle`.
4. (Opcjonalnie) Na podobiekt `Gauge_Glass` dodaj komponent `VRGaugeTapReceiver.cs` oraz prosty `BoxCollider` lub `MeshCollider` (jako Trigger lub fizyczna kolizja dla dłoni gracza).
5. Podepnij wywołanie `gaugeController.SetValue(cisnienie)` ze swojego skryptu symulacji reaktora (`ReactorCoreSimulation.cs`).

---

## 👓 Konfiguracja LOD Group w Unity (Optymalizacja VR)

1. Stwórz pusty GameObject o nazwie `Gauge_Soviet_LODGroup`.
2. Dodaj komponent **LOD Group**.
3. Jako **LOD 0** wstaw `Gauge_Soviet_Pressure_LOD0` (0% - 30% dystansu kamery).
4. Jako **LOD 1** wstaw `Gauge_Soviet_Pressure_LOD1` (30% - 60% dystansu).
5. Jako **LOD 2** wstaw `Gauge_Soviet_Pressure_LOD2` (60% - 100% dystansu).
6. Zapisz całość jako **Prefab** (`.prefab`) w folderze projektu Unity.
