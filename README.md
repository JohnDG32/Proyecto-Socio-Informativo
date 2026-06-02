# Visualizador de Grafos BFS / DFS — Windows Forms C#

## Requisitos
- .NET 6 SDK o superior (Windows)
- Visual Studio 2022 **o** `dotnet CLI`

---

## Cómo ejecutar

### Opción A — Visual Studio 2022
1. Abre la solución: `Archivo → Abrir → Proyecto/Solución → GrafoBFSDFS.csproj`
2. Pulsa **F5** para compilar y ejecutar.

### Opción B — Terminal / Línea de comandos
```bash
cd GrafoBFSDFS
dotnet run
```

Para generar el ejecutable:
```bash
dotnet publish -c Release -r win-x64 --self-contained true
```
El `.exe` queda en `bin/Release/net6.0-windows/win-x64/publish/`.

---

## Archivos del proyecto

| Archivo | Descripción |
|---|---|
| `Form1.cs` | Lógica principal: grafo, BFS, DFS, dibujado |
| `Form1.Designer.cs` | Inicialización mínima del formulario |
| `Program.cs` | Punto de entrada `Main()` |
| `GrafoBFSDFS.csproj` | Configuración del proyecto |

---

## Uso de la aplicación

### Construir el grafo
| Control | Acción |
|---|---|
| **⊕ Nodo** | Clic en el canvas → agrega un nodo |
| **— Arista** | Clic nodo origen → clic nodo destino → conecta |
| **↔ Mover** | Arrastra nodos para reposicionarlos |
| **✕ Eliminar** | Clic sobre nodo o arista para borrarlo |
| **Tipo grafo** | Selector "No dirigido / Dirigido" |

### Ejecutar el recorrido
1. Selecciona **◈ BFS** o **◉ DFS** → el botón se activa
2. Pulsa **▶ INICIAR RECORRIDO**
3. Usa **⏭ Paso** para avanzar uno a uno
4. Usa **▶ Play / ⏸ Pause** para ejecución automática
5. Ajusta la velocidad con el slider

### Panel lateral
- **Cola / Pila**: muestra la estructura en tiempo real
- **Visitados**: nodos ya procesados
- **Log**: historial de cada evento

### Código de colores
| Color | Significado |
|---|---|
| 🔵 Azul | Nodo sin visitar |
| 🟡 Naranja | Nodo inicial |
| 🔴 Rojo | Nodo en proceso |
| 🟣 Morado | En cola / pila |
| 🟢 Verde | Nodo visitado |
| Verde (arista) | Arista recorrida |
