# Animal Photograph

**Unity 6 · URP · Optimización de rendimiento en equipo**

En este juego de fotografía, el jugador recorre un bosque para encontrar animales. Al inicio, la escena corría a **10,3 FPS** en el equipo de prueba. Después de optimizarla, alcanzamos una media de **unos 70 FPS**, por encima del objetivo de 60 FPS.

[Descargar el informe técnico (PDF, 3 páginas)](https://github.com/Verdejo1996/Optimization-Project/raw/refs/heads/main/docs/Animal_Photograph_Optimizacion.pdf) · [Abrir la versión optimizada](https://github.com/Verdejo1996/Optimization-Project/tree/juego-optimizado) · [English overview](#english-overview)

## Resultados

| Medición | Antes | Después | Herramienta |
| --- | ---: | ---: | --- |
| Fotogramas por segundo | 10,3 | ≈70 | Estadísticas de Unity |
| Llamadas de renderizado | 93.227 | 1.365 | Frame Debugger |
| Tiempo de CPU de `OptimUnit.cs` | 34,74 ms | 0,93 ms | Profiler |
| Dibujo de mallas en la prueba de LOD | 6,16 ms | 2,61 ms | Profiler |

Medimos el rendimiento en un Ryzen 7 9700X, una GeForce RTX 4070 Super de 12 GB y 32 GB de RAM. Las dos primeras filas comparan el estado inicial con el resultado final. Las otras dos corresponden a pruebas parciales y sus tiempos no se suman.

## Qué cambiamos

- **Mariposas.** Simplificamos las mallas y el código de movimiento, redujimos la población y desactivamos la proyección de sombras en estos modelos.
- **Vegetación y animales.** Usamos GPU Instancing para objetos repetidos, SRP Batcher para materiales compatibles y niveles de detalle según la distancia.
- **Visibilidad y texturas.** Trabajamos en la oclusión de objetos ocultos, la compresión de texturas y el uso de mipmaps.

## Abrir la escena

La rama [`juego-optimizado`](https://github.com/Verdejo1996/Optimization-Project/tree/juego-optimizado) reúne los cambios del equipo. Para revisar esa versión con Git LFS instalado, ejecutá lo siguiente.

```bash
git lfs install
git clone --branch juego-optimizado https://github.com/Verdejo1996/Optimization-Project.git
cd Optimization-Project
git lfs pull
```

Abrí la carpeta desde Unity Hub con **Unity 6000.0.78f1**. Cargá [`Assets/Scenes/TerrainDemoScene.unity`](https://github.com/Verdejo1996/Optimization-Project/blob/juego-optimizado/Assets/Scenes/TerrainDemoScene.unity) y entrá en Play Mode.

## Pruebas manuales sugeridas

Para comparar versiones, mantené la misma resolución, calidad gráfica, posición de cámara y trayectoria. Registrá el hardware y la versión probada junto con cada medición.

| Acción | Resultado esperado |
| --- | --- |
| Recorrer el bosque y acercarse a las rocas y los árboles. | Las mallas cambian de nivel de detalle sin desaparecer al acercarse. |
| Rodear una construcción y volver a mirar hacia un objeto que estaba oculto. | El objeto vuelve a dibujarse cuando queda a la vista. |
| Visitar la zona de mariposas y revisar `OptimUnit.cs` en el Profiler. | Las mariposas se mueven y el tiempo de CPU es inferior al de la versión inicial en condiciones comparables. |

## Equipo

Milena Manghi Y Scheck, Tiago Agustin Tittonell, Santiago Verdejo, Valentín Viñuela y Luciano Ezequiel Gonzalez. Trabajo práctico integrador de Técnicas de Optimización, 2026.

**Aporte de Santiago Verdejo** · [Occlusion culling](https://github.com/Verdejo1996/Optimization-Project/commit/6ad3e58d) y [compresión de texturas](https://github.com/Verdejo1996/Optimization-Project/commit/096fa05f).

[Escena base de Unity Terrain](https://assetstore.unity.com/packages/3d/environments/landscapes/unity-urp-terrain-terrain-sample-project-213197)

## English overview

Our five-person team optimized a Unity 6 wildlife photography scene. On our test machine, the frame rate rose from **10.3 to about 70 FPS** and the render call count fell from **93,227 to 1,365**. Santiago Verdejo worked on occlusion culling and texture compression.

Open the [optimized branch](https://github.com/Verdejo1996/Optimization-Project/tree/juego-optimizado) in Unity 6000.0.78f1 with Git LFS, load `Assets/Scenes/TerrainDemoScene.unity` and enter Play Mode. The [technical report in Spanish](https://github.com/Verdejo1996/Optimization-Project/raw/refs/heads/main/docs/Animal_Photograph_Optimizacion.pdf) includes the test hardware, measurements and changes.
