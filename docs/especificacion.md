# Especificación de GST-FIT-Generator

Acordada en la entrevista del 2026-10-27. El vocabulario está en `GLOSSARY.md`.

## Objetivo

App de escritorio en .NET 10 con Avalonia donde se crean los datos del FIT de una pieza (proyecto, referencias, features, tecnologías, locations, auxiliares, Screen Names y control de versiones) y que, a partir de ellos, genera:

- La **plantilla Excel** que hasta ahora se rellenaba a mano, con todas sus hojas y las columnas calculadas (V-Z). Las listas de textos del HMI que iban en AD-AK salen ahora en XML (#71).
- A partir de esos datos: el **Excel FIT** para la plataforma I4 de GESTAMP, `User_TableInfo_DB.db`, `User_Config_Reference_FB.awl`, `CheckTechTemplate_DB.db` y los `CheckTechTemplate_DB_Init_<fixture>.scl`.

## Interfaz

- Interfaz: barra superior con iconos, tema claro, oscuro o según el sistema, idioma castellano o inglés, aviso de versión nueva, deshacer y rehacer, y aviso al cerrar con cambios sin guardar.
- Ejecutable para Windows.
- Panel izquierdo con el árbol del proyecto: datos del proyecto, tecnologías, locations, referencias, auxiliares, pantallas (un solo menú con Screen Names y Pantallas de techs), control de versiones y tamaños.

## Archivos

- Proyecto: un archivo `.fitproj` que se guarda donde se quiera y se puede exportar e importar.
- Catálogo de tipos de feature: común a todos los proyectos. Se exporta e importa.
- Salida: carpeta elegida por proyecto y recordada. Cada casilla escribe en su subcarpeta: `Plantilla/`, `FIT/`, `TableInfo_DB/`, `Config_Reference_FB/`, `CheckTech_DB/` y `Pantallas/`.
- La plantilla generada se llama `<nombre>_FIT_rev<N>_<fecha>.xlsx`, donde N es el número de revisión que el usuario pone a mano en el proyecto (al importar una plantilla se toma de su nombre), y el Excel FIT se llama `<nombre>_FIT_<fecha>.xlsx`.

## Proyecto

- Tiene un nombre (por ejemplo `ABC_XYZ`), una planta (`Plant`, columna A) y una línea (`Line`, columna B).
- Admite hasta 32 referencias, que es el máximo del FB.
- Tecnologías del proyecto: de la 0 a la 10, con el nombre editable. La 0 es «No technology» y la 10 es la última posible. Dan la lista de textos `CO_Traceability_Tech`.
- Cada tipo de feature del catálogo tiene, dentro del proyecto, el número de tecnología que le corresponde.
- Locations del proyecto: nombre y número. Al editar features se elige por nombre; en lo generado se escribe el número.

## Catálogo de tipos de feature

- Es la hoja `Feature Type Table`: número, proceso y detalle. En las features aparece como `Process | Detail`.
- Se puede crear y modificar desde la app.

## Referencias y features

- Cada referencia (`PartReference` 1, 2…) tiene su lista de features.
- Campos de una feature: uno o más grupos Fixture / LayoutName (Asset) / Working (sin límite), FeatureReferenceClient, tipo de feature, location, FeatureId y CriticalFeature.
- Edición en una tabla tipo Excel: una fila por feature, con desplegables para el tipo y la location y una casilla para CriticalFeature. Los grupos de fixture se editan en un panel lateral al seleccionar la fila. Al hacer doble clic se abre la feature en un formulario (si no complica en exceso; si no, solo tabla).
- Una feature nueva se coloca justo detrás de la seleccionada y copia de ella los fixtures, el tipo y la location.
- Se pueden pegar varias filas copiadas de un Excel para crear features de golpe.
- El FeatureId se propone a partir del FeatureReferenceClient (`W69` → `10069`, `W73_01` → `17301`) y se puede editar. Se avisa si un FeatureId se repite dentro de la misma referencia.
- Botón «Duplicar referencia»: crea una referencia nueva con todas las features, reservas incluidas.

## Orden, pointers y offsets

- Las features de cada referencia se agrupan por tecnología. Dentro de cada tecnología mantienen el orden de la lista.
- Por cada feature se calcula:
  - **Pointer**: su posición dentro de su tecnología y su referencia.
  - **Main Pointer**: su posición global en la referencia.
  - **Offset**: `RRTTPPP` (referencia, tecnología y pointer).
- **Los pointers nunca cambian solos.** Solo cambian cuando el usuario intercala, arrastra o borra una feature.
- La tabla muestra un bloque por tecnología, con el pointer y el offset visibles en todo momento. Las features se reordenan arrastrándolas dentro de su bloque; para pasar una a otra tecnología se le cambia el tipo.
- Al abrir una referencia, todas sus tecnologías salen plegadas: solo se ven las cabeceras con sus posiciones y reservas. Cada tecnología se pliega o despliega desde su cabecera, y todas a la vez con el botón de la barra. Mientras la app está abierta, cada referencia recuerda qué tecnologías se han desplegado; al abrir otro proyecto se empieza de nuevo con todo plegado. Ir a una feature (desde un aviso, al añadirla o al cambiarla de tecnología) despliega su tecnología.
- La ficha de la derecha (todos los campos y utillajes de la feature seleccionada) se abre con doble clic en una fila o con su botón. Al cambiar de referencia queda como estaba en la última: abierta o cerrada. La primera vez sale cerrada.
- Al cambiar el tipo de una feature a otra tecnología, la feature pasa al final del bloque de esa tecnología y la app avisa de que se desplazan pointers.
- Al borrar una feature, la app pregunta: «Convertir en reserva (no se mueve nada)» (opción por defecto) o «Borrar del todo (se desplazan N features)».
- Al generar, si algún offset ha cambiado desde la última generación, la app enseña la lista de cambios antes de escribir los archivos.

## Reservas

- Son un tipo comodín que se elige a mano: «Reserva de <tecnología>».
- Cuentan para pointers, offsets y tamaños.
- No salen en el Excel FIT, en el FB ni en `CheckTechTemplate`. En las listas de textos del HMI salen con su offset, el texto `Reserva`, FeatureId 0 y sin LayoutName.
- Una reserva se convierte en feature real cambiándole el tipo. Si el tipo nuevo es de la misma tecnología, conserva su pointer.

## Tamaños

- Tabla de referencias × tecnologías con el número de features más reservas de cada casilla y el nombre de la constante de TIA que dimensiona el array (`Tech02_Ref_01 = 45`).
- Botón «Copiar» para llevarla a TIA.

## Auxiliares

- Equivalen a la hoja `PLC-Aux`: Asset, Working y FeatureId.
- Salen al final del Excel FIT, con PartReference 99, y al final de cada `TableInfo`.
- No cuentan para pointers, HMI, FB ni tamaños.

## Screen Names

- 24 filas con nombre y descripción.
- El nombre se rellena a partir de un prefijo del proyecto, que es el nombre de la primera pantalla sin `_Traceability_01` (p. ej. `CO_0000_100`). Como en TIA, el número del final del prefijo aumenta en uno en cada pantalla: `CO_0000_100_Traceability_01`, `CO_0000_101_Traceability_02` … `CO_0000_123_Traceability_24`. La descripción se escribe a mano.
- Van a la hoja `Screens Names` de la plantilla, de donde sale la lista de textos `CO_Traceability_ID` del HMI: el subtítulo de cada pantalla de trazabilidad.

## Pantallas de techs

Acordado en la entrevista del 2026-10-28.

- Pantallas de trazabilidad del HMI (WinCC Comfort/Advanced) con un faceplate `TechLayout` por feature, que enseña el estado de su tecnología. Se generan como XML para importar en TIA, una por pantalla, en `Pantallas/`.
- En el árbol, «Pantallas de techs»: la **lista de recuadros** (referencia, recuadro, features y **pantalla**), los **nombres cortos** de Fixtures y Assets, los avisos del reparto y una **vista previa** de cada pantalla.
- Recuadros: uno por Fixture, para todas las tecnologías, en el orden de la lista de features. El título es el Fixture o su nombre corto. Dentro, una columna por Asset, ordenadas por nombre de Asset; las filas, por Main Pointer. Una columna demasiado larga sigue en otra al lado; un recuadro más ancho que la pantalla sigue en otro con «(cont.)».
- Mismo tamaño (#68): los recuadros con el mismo número de features (y el mismo «Tamaño %») miden todos lo mismo en todo el proyecto: el ancho y el alto del mayor de ellos. El contenido va arriba a la izquierda dentro del recuadro.
- Cada fila: el texto «Asset - FeatureReferenceClient» (con el nombre corto del Asset si lo tiene) y su faceplate, con `Status = Tech_Status_<Main Pointer>`, `Position_tech_in = Int_Value_<Pointer>`, `Number_tech_in = Int_Value_<tecnología>` y `Reference_in = Int_Value_<referencia>`. Las salidas `Status_Out`, `Number_Tech_out`, `Pos_Tech_out` e `ID_out` van a `GlobalStatus`, `Form_TECH`, `Form_POS` y `Form_ID`.
- Una feature hecha en varios Fixtures sale una sola vez, en el primero: la característica existe una vez en la pieza (los demás son estaciones duplicadas). Las de tecnología 0 no salen; las que no tienen Fixture van al recuadro «Sin fixture», con aviso.
- Reparto (#68, decidido con el usuario el 2026-12-10): cada recuadro (un Fixture de una referencia; en las reservas, una tecnología de una referencia) se asigna a una **pantalla** de la 1 a la 24 en la lista, o desde el panel del recuadro elegido. Dentro de cada pantalla se colocan solos: primero los movidos a mano, en su sitio, y luego los demás en orden, cada uno en el hueco libre más arriba y a la izquierda. **Si no cabe, es un error** y no se genera: ya no pasa a la pantalla siguiente ni prueba columnas más bajas (lo dejaría de otro tamaño que los de sus mismas features); hay que llevarlo a otra pantalla, partirlo o cambiar sus filas por columna. En la vista previa se ve en la esquina del lienzo, encima de otros.
- Una pantalla es de una sola referencia (o de reservas): recuadros de dos en la misma pantalla es un error. Un recuadro sin pantalla no sale, con un aviso por referencia que los nombra. Una parte «(cont.)» sin pantalla propia va con la primera parte («Con la 1.ª parte»). Los botones de pantalla anterior y siguiente enlazan las pantallas de la misma referencia por orden de número, aunque no sean seguidas.
- Ya no hay pantalla de inicio: los proyectos guardados con ella se abren con los recuadros sin pantalla (no había ninguno con pantallas en uso).
- Reservas: un recuadro por referencia y tecnología con el texto «Tecnología - Pointer»; solo salen los que tienen pantalla.
- Al generar, la descripción vacía de Screen Names de cada pantalla usada se rellena con «RefN Techs» o «Reservas».
- La parte fija de cada pantalla es la del estándar SICAR@GST: plantilla `CC_0000_ScreenTemplate`, eventos `ClearScreen` y `GenerateScreen` (menú), botones Leyenda, Enclavamiento e I4.0, `ScreenLocking`, cabecera y subtítulo con la lista `CO_Traceability_ID` y `Int_Value_<NN>`. Los botones de pantalla anterior y siguiente solo enlazan pantallas de la misma referencia (o de reservas).
- Estilo de cada proyecto, en el bloque «Estilo»: colores (fondo y borde del recuadro, franja y texto del título, texto de las filas) con selector de color, letra del título y de las filas (8 a 30), alto de fila (más que el faceplate, hasta 80) y separación entre recuadros (0 a 60). «Restaurar estilo por defecto» vuelve al de serie: sobrio, con recuadros claros y el título en una franja, para que destaque el estado de los faceplates. La vista previa cambia al momento.
- Tamaño de pantalla (en el mismo bloque, #65): ancho y alto de las pantallas del HMI, de 320 a 7680. Tienen que ser los de las pantallas de ese panel en TIA (los de su `CC_0000_ScreenTemplate`), que no son la resolución del panel: un panel de 1920×1080 las tiene de 1920×965. Con otro tamaño, aunque sea 1 píxel, TIA V19 se cierra al importar la pantalla (`HmiNonRecoverableException` en `HmiScreen.CheckConsistencyWidthAndHeight`), sin devolver un error; pasó con 966 y con 1080 en un panel de 965. De serie 1920×966, el de la plantilla de la app y el de los proyectos guardados antes; se guarda con el proyecto y «Restaurar estilo por defecto» lo conserva. La pantalla del XML sale con ese tamaño y la parte fija se recoloca: `ScreenLocking` y la línea de la cabecera a todo lo ancho (el `ScreenLocking`, de 964 de alto hasta 966 y 1 px menos que la pantalla por debajo, como en las pantallas SICAR del panel de 965; en pantallas más altas crece con ellas), los botones de la cabecera pegados a la derecha y el título, el subtítulo y los botones de pantalla anterior y siguiente, centrados. El lienzo y la vista previa usan la misma resolución.
- «Leer de un XML exportado…» (#74): toma el ancho y el alto de una pantalla o de la plantilla `CC_0000_ScreenTemplate` del panel exportadas de TIA a XML, en un solo paso que se deshace junto. Hace falta porque el tamaño cambia de un proyecto a otro aunque la resolución del HMI sea la misma (1920×1080): en 31228_PLC1 (++1OP12) es 1920×965 y en 31228_PLC2 (++2OP12) 1920×966. Si el XML no es una pantalla o no trae un tamaño válido, avisa y no cambia nada.
- Lienzo (en el mismo bloque, ahora «Estilo y lienzo», plegado por defecto): los cuatro márgenes de la zona donde van los recuadros (de serie 16, 100, 16 y 126 píxeles de la pantalla) y el ancho del faceplate (16 a 80; el alto sale de su proporción 34×35, como permite el `TechLayout` con `KeepRatio`). La vista previa dibuja el lienzo con una línea discontinua.

### Retoques a mano (acordado en la entrevista del 2026-10-28, #36)

- El reparto sigue siendo automático; cada recuadro se puede **retocar** y lo que no se toca se sigue colocando solo, en los huecos que dejan los retocados.
- En la vista previa, un clic elige un recuadro y arrastrarlo lo mueve, ajustado a una rejilla de 8 px. El recuadro elegido abre un panel con **Pantalla** («—» o de la 01 a la 24), **X**, **Y**, **Filas por columna** (vacío: las que quepan), **Partir antes de** un Asset y **Colocación automática** (quita los retoques del recuadro y de sus partes menos su pantalla). «Recolocar todo automáticamente» quita todos menos las pantallas. Todo se puede deshacer.
- Partir solo entre Assets: la parte nueva es «Fixture (cont.)», va en la pantalla de la primera parte hasta que se le dé otra y se mueve por su cuenta.
- Tamaño (#42): arrastrando la esquina inferior derecha del recuadro, o con «Tamaño %» en el panel (40 a 200 %, de 5 en 5 al arrastrar), se escala el recuadro entero: letras, faceplates y alto de fila en proporción, solo en ese recuadro. Las columnas no cambian; para cambiar su forma sigue estando «Filas por columna». Los márgenes interiores del recuadro no se escalan.
- Si cambian las features, el recuadro retocado se queda donde está y crece; si pisa a otro retocado o se sale del lienzo, sale un aviso. Un Fixture nuevo sale sin pantalla, con su aviso.
- Los retoques se guardan en el proyecto por referencia y Fixture, con su pantalla (1…24). Si el Fixture cambia de nombre pero no de contenido, el retoque sigue: se reconoce por sus features (el recuadro que comparta al menos la mitad). Si ya no hay ninguno, el retoque no se aplica y sale un aviso.
- Pendiente: no se comprueba que existan en el HMI las variables `Tech_Status_NNN` e `Int_Value_NNN` que se usan.


## Control de versiones

- Lista de cambios con fecha y descripción, que da la hoja `Control Versiones`.
- Al generar, si hay cambios desde la última generación, la app propone añadir una entrada.

## Importar una plantilla existente

- Botón «Importar plantilla Excel»: crea un proyecto a partir de una plantilla como las de hasta ahora (hojas `PLC-RefN`, `PLC-Aux`, `Screens Names`, `Feature Type Table` y `Control Versiones`).
- Los tipos de feature que no estén en el catálogo se añaden a él. Si un número ya existe con otro texto, se queda el del catálogo y la app enseña las diferencias.
- La tecnología de cada tipo pasa al proyecto, y también la lista de tecnologías (AJ-AK) si la plantilla la tiene (las generadas desde #71 ya no la llevan: se quedan los nombres de serie).
- FeatureId con ceros delante (#51): si la plantilla o el FIT lo traen como texto con ceros (`00132`), el proyecto guarda sus cifras («Cifras del FeatureId» en Proyecto; 0 = sin ceros) y la app, el Excel FIT y la plantilla lo escriben así. El código de PLC lleva el número.
- Valen las plantillas en inglés: en `Control Versiones` la cabecera puede ser `Fecha` o `Date`. La revisión se toma de `_rev<N>_` o de `_v<N>` al final del nombre del archivo (#46).

### Recuperar datos de otras instalaciones (#46)

- Si el libro no tiene hojas `PLC-RefN` pero sí la hoja `FIT` (el Excel FIT de la plataforma I4), se importa de ella: una feature por cada grupo de filas seguidas con la misma referencia, FeatureReferenceClient, tipo, Location, FeatureId y CriticalFeature (cada fila es un utillaje, con LayoutName y Working). PartReference 99 son los auxiliares.
- El tipo se busca en el catálogo por su texto sin espacios ni mayúsculas («ArcWeld | Standard» = «Arc Weld |Standard»). Si no está, se añade al catálogo con el número siguiente al último.
- La hoja FIT no trae la tecnología de cada tipo ni el Fixture (salvo en Asset, si se rellenó): la app lo avisa para rellenarlos a mano.
- «Más → Importar referencias de un Excel…» lleva al proyecto abierto las referencias de una plantilla o de un Excel FIT, sin empezar un proyecto nuevo: la referencia con el mismo número se sustituye y las demás se añaden. También pasan las locations y las tecnologías de tipo que el proyecto no tenga, y la planta y la línea si estaban vacías; lo demás del proyecto no se toca. Antes enseña qué se sustituye y qué se añade, y se puede deshacer. Las referencias que pasarían del máximo del FB no se importan y se avisa.

## Generar

- Casillas para elegir qué se genera: Plantilla Excel, Excel FIT, `User_TableInfo_DB`, `User_Config_Reference_FB`, `CheckTechTemplate_DB` y Pantallas de trazabilidad (XML).
- Plantilla Excel: una hoja `PLC-RefN` por referencia, con los grupos de fixture seguidos (solo los que usa esa referencia, al menos uno, desplazando las columnas siguientes; #49), V-Z (Feature Type, Tech, Pointer, Main Pointer, Offset) en la plantilla de siempre, con 4 grupos. Las cuatro listas del HMI (antes AD-AK) ya no van en la plantilla (#71). Además lleva las hojas `PLC-Aux`, `Screens Names`, `Feature Type Table` y `Control Versiones`.
- Listas de textos del HMI (#71): casilla «Listas de textos del HMI (XML)», en la subcarpeta `Listas de textos`. Cuatro XML para importar en TIA: `CO_Traceability_Tech_Description` (offset → FeatureReference Client o `Reserva`), `CO_Traceability_Tech_ID` (offset → FeatureId; 0 en reservas), `CO_Traceability_Tech_Place` (offset → LayoutName del primer Fixture) y `CO_Traceability_Tech` (número → nombre de la tecnología). Todas las referencias en la misma lista, ordenadas por valor; el offset va como número (0102001 → 102001). El texto es el mismo en los tres idiomas del proyecto de TIA (es-ES, en-US, de-DE).
- Excel FIT, `User_TableInfo_DB` (`TableInfo_1…N`, una tabla por cada columna de fixture usada), `User_Config_Reference_FB` y `CheckTechTemplate_DB` con sus init SCL: el número de tecnología se escribe siempre con 2 cifras (`Tech02`, `Tech10`).

## Decisiones técnicas

- Solución .NET 10: `GstFitGenerator.Core` (modelo, cálculo, lectura y escritura) con tests, y `GstFitGenerator.App` (Avalonia).
- Los tests comprueban lo generado con datos de prueba inventados.
- Lo que se guarda en el proyecto es el orden de las features; los pointers se calculan a partir de él. Para poder comparar, se guardan los offsets de la última generación.
- `./checks.sh` compila con los avisos como errores y pasa los tests.
