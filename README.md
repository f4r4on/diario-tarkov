# Diario de Tarkov

Programa para Windows que lleva tu progreso de Escape From Tarkov, con PVE y PVP por separado: dinero por raid con gráficas, misiones en árbol, Hideout, llaves, objetos, munición, armas con sus componentes, favoritos y notas.

## Instalar

1. Descarga `Instalar-Diario-de-Tarkov.exe` desde [Releases](https://github.com/f4r4on/diario-tarkov/releases/latest).
2. Ábrelo. Se instala solo para tu usuario, sin permisos de administrador.

Requiere Windows 10 u 11 de 64 bits con WebView2, que Windows 11 ya incluye.

**Aviso de Windows:** el instalador no tiene firma digital, así que SmartScreen puede mostrar «Windows protegió su PC» con editor desconocido. Todo el código está aquí y puedes compilarlo tú. Para comprobar que tu descarga es la original, compara su huella con la que aparece en la versión publicada:

```powershell
Get-FileHash .\Instalar-Diario-de-Tarkov.exe
```

## Tus datos

Se guardan solo en tu ordenador, en `Documentos\Diario de Tarkov`. El programa no envía nada a internet; los enlaces a mapas y a la wiki se abren en tu navegador. Desinstalarlo no borra los datos.

## Compilar

```powershell
powershell -ExecutionPolicy Bypass -File .\compilar.ps1
```

Usa el compilador que trae Windows. El instalador queda en `dist`.

- `web/`: interfaz en HTML y fotos.
- `src/`: ventana de Windows e instalador.
- `lib/`: WebView2 de Microsoft, con su licencia.

## Créditos

Datos de [tarkov.dev](https://tarkov.dev) y de la [wiki de Escape from Tarkov](https://escapefromtarkov.fandom.com). Proyecto de aficionado sin relación con Battlestate Games. Los nombres e imágenes del juego pertenecen a sus dueños.
