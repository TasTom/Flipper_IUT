# Dépendances WebGL de Visual Pinball Engine

Le paquet `org.visualpinball.engine.unity` ne fournit ses assemblys managés que
pour Windows, macOS, Linux, Android et iOS — aucun dossier `WebGL`. Sans ces
fichiers, un build WebGL échoue à la compilation (`NLog`, `OpenMcdf`, `NetVips`,
`SharpZipLib`, `StbImageSharp`, `ZstdSharp`, `VisualPinball.Resources`…).

Ce dossier est donc une copie **WebGL uniquement** des assemblys managés du
paquet (`VisualPinball.Unity/Plugins/win-x64/`), avec un `.meta` qui les active
pour `WebGL` seulement. L'éditeur et les builds desktop continuent d'utiliser
ceux du paquet : aucune duplication d'assembly au chargement.

`NetMiniZ.dll` est un stub managé (compilé depuis `Tools/build/NetMiniZStub`,
retiré après usage) : le vrai est un assembly mixte x86_64, indisponible en
WebGL. Il ne sert qu'à lire les tables `.vpx` (VPT), jamais au runtime du jeu —
les tables sont des scènes Unity. Le stub lève une exception explicite si on
l'appelle.

## Rebuild

Unity 6000.6.0f1 et son module WebGL :

```
Pinball > WebGL > Build Vosges Mania
```

ou en batchmode :

```
Unity.exe -batchmode -nographics -projectPath <projet> ^
  -executeMethod BuildWebGL.BuildFromCommandLine -quit
```

Sortie : `Tools/build/WebGL/VosgesMania/`. Le template de chargement est
`Assets/WebGLTemplates/VosgesMania/index.html`. Le build est ensuite publié dans
le dépôt `TasTom/vosges-mania` (GitHub Pages), pas dans le portfolio : le plan
Hobby de Vercel plafonne les fichiers statiques à 100 Mo par déploiement.
