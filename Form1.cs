using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace GrafoBFSDFS
{
    public partial class Form1 : Form
    {
        // Panel con DoubleBuffered accesible
        private class BufferedPanel : Panel
        {
            public BufferedPanel() { this.DoubleBuffered = true; }
        }
        // ─── Clases del grafo ───────────────────────────────────────────────
        private class Nodo
        {
            public int Id;
            public float X, Y;
            public EstadoNodo Estado = EstadoNodo.Normal;
            public static readonly float Radio = 22f;

            public Nodo(int id, float x, float y) { Id = id; X = x; Y = y; }

            public bool Contiene(float px, float py) =>
                Math.Sqrt(Math.Pow(px - X, 2) + Math.Pow(py - Y, 2)) <= Radio + 4;

            public RectangleF Bounds =>
                new RectangleF(X - Radio, Y - Radio, Radio * 2, Radio * 2);
        }

        private class Arista
        {
            public int Desde, Hasta;
            public bool Resaltada;
            public Arista(int desde, int hasta) { Desde = desde; Hasta = hasta; }
        }

        private enum EstadoNodo { Normal, Inicio, Visitado, Actual, EnCola }
        private enum ModoEdicion { AgregarNodo, AgregarArista, Mover, Eliminar }
        private enum TipoBusqueda { Ninguna, BFS, DFS }

        // ─── Datos del grafo ────────────────────────────────────────────────
        private List<Nodo> nodos = new List<Nodo>();
        private List<Arista> aristas = new List<Arista>();
        private int nextId = 0;
        private bool esGrafoDirigido = false;

        // ─── Estado de edición ──────────────────────────────────────────────
        private ModoEdicion modoActual = ModoEdicion.AgregarNodo;
        private Nodo nodoOrigenArista = null;
        private Nodo nodoDragging = null;
        private PointF dragOffset;

        // ─── Estado del algoritmo ───────────────────────────────────────────
        private TipoBusqueda busquedaSeleccionada = TipoBusqueda.Ninguna;
        private bool algoritmoActivo = false;
        private CancellationTokenSource cts;
        private int velocidadMs = 600;

        // ─── Controles UI ───────────────────────────────────────────────────
        private BufferedPanel panelCanvas;
        private Panel panelToolbar;
        private Panel panelSidebar;
        private Panel panelBotones;
        private ListBox lstLog;
        private ListBox lstCola;
        private ListBox lstVisitados;
        private Label lblEstructuraTitulo;
        private Label lblInfo;
        private Button btnIniciarRecorrido;
        private Button btnBFS, btnDFS;
        private Button btnAgregarNodo, btnAgregarArista, btnMover, btnEliminar;
        private Button btnPaso, btnPlay, btnReset, btnEjemplo, btnLimpiar;
        private TrackBar trkVelocidad;
        private Label lblVelocidad;
        private ComboBox cmbTipoGrafo;

        // ─── Paso a paso ────────────────────────────────────────────────────
        private Queue<Action> pasos = new Queue<Action>();
        private bool modoPaso = false;

        public Form1()
        {
            InitializeComponent();
            ConfigurarUI();
            AgregarLog("Bienvenido al visualizador de grafos BFS/DFS", Color.DodgerBlue);
            AgregarLog("Agrega nodos haciendo clic en el canvas", Color.Gray);
        }

        // ════════════════════════════════════════════════════════════════════
        //  CONFIGURACIÓN DE LA INTERFAZ
        // ════════════════════════════════════════════════════════════════════
        private void ConfigurarUI()
        {
            this.Text = "Visualizador de Grafos — BFS / DFS";
            this.Size = new Size(1280, 1024);
            this.MinimumSize = new Size(1024, 768);
            this.BackColor = Color.FromArgb(245, 245, 250);
            this.Font = new Font("Segoe UI", 9f);
            this.StartPosition = FormStartPosition.CenterScreen;

            // ── Toolbar superior ───────────────────────────────────────────
            panelToolbar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 120,
                BackColor = Color.FromArgb(30, 30, 46),
                Padding = new Padding(14, 12, 14, 12)
            };

            // Grupo: Modo edición
            btnAgregarNodo  = CrearBotonToolbar("⊕ Nodo",     Color.FromArgb(59, 139, 212));
            btnAgregarArista= CrearBotonToolbar("— Arista",   Color.FromArgb(80, 80, 110));
            btnMover        = CrearBotonToolbar("↔ Mover",    Color.FromArgb(80, 80, 110));
            btnEliminar     = CrearBotonToolbar("✕ Eliminar", Color.FromArgb(180, 60, 60));

            // Separador visual
            Label sep1 = new Label { Text = "|", ForeColor = Color.FromArgb(80,80,110),
                AutoSize = true, Margin = new Padding(6,8,6,0), Font = new Font("Segoe UI",14f) };

            // Grupo: Tipo de búsqueda (radio visual)
            btnBFS = CrearBotonToolbar("◈ BFS", Color.FromArgb(80, 80, 110));
            btnDFS = CrearBotonToolbar("◉ DFS", Color.FromArgb(80, 80, 110));

            Label sep2 = new Label { Text = "|", ForeColor = Color.FromArgb(80,80,110),
                AutoSize = true, Margin = new Padding(6,8,6,0), Font = new Font("Segoe UI",14f) };

            // ── BOTÓN PRINCIPAL: INICIAR RECORRIDO ─────────────────────────
            btnIniciarRecorrido = new Button
            {
                Text     = "▶  INICIAR RECORRIDO",
                Size     = new Size(240, 46),
                Margin   = new Padding(8, 8, 8, 8),
                FlatStyle= FlatStyle.Flat,
                BackColor= Color.FromArgb(50, 50, 50),
                ForeColor= Color.FromArgb(100, 100, 100),
                Font     = new Font("Segoe UI", 10.5f, FontStyle.Bold),
                Enabled  = false,
                Cursor   = Cursors.Hand,
            };
            btnIniciarRecorrido.FlatAppearance.BorderColor = Color.FromArgb(70,70,70);
            btnIniciarRecorrido.FlatAppearance.BorderSize  = 1;
            btnIniciarRecorrido.Click += (s, e) => IniciarRecorrido();

            Label sep3 = new Label { Text = "|", ForeColor = Color.FromArgb(80,80,110),
                AutoSize = true, Margin = new Padding(6,8,6,0), Font = new Font("Segoe UI",14f) };

            // Velocidad
            Label lblVelLbl = new Label { Text = "Vel:", ForeColor = Color.Silver,
                AutoSize = true, Margin = new Padding(4,10,2,0) };
            trkVelocidad = new TrackBar { Minimum=1, Maximum=5, Value=3,
                Width=140, Height=34, TickFrequency=1, Margin=new Padding(0,6,0,0),
                BackColor=Color.FromArgb(30,30,46) };
            trkVelocidad.ValueChanged += (s,e) => ActualizarVelocidad();
            lblVelocidad = new Label { Text = "×3", ForeColor = Color.Silver,
                AutoSize = true, Margin = new Padding(4,8,10,0) };

            Label sep4 = new Label { Text = "|", ForeColor = Color.FromArgb(80,80,110),
                AutoSize = true, Margin = new Padding(6,8,6,0), Font = new Font("Segoe UI",14f) };

            // Paso / Reset / Ejemplo
            btnPaso   = CrearBotonToolbar("⏭ Paso",   Color.FromArgb(80,80,110));
            btnPlay   = CrearBotonToolbar("⏸ Pause",  Color.FromArgb(80,80,110));
            btnReset  = CrearBotonToolbar("↺ Reset",   Color.FromArgb(80,80,110));
            btnEjemplo= CrearBotonToolbar("✦ Ejemplo", Color.FromArgb(80,80,110));
            btnLimpiar= CrearBotonToolbar("⊘ Limpiar", Color.FromArgb(160,60,60));
            btnPaso.Enabled  = false;
            btnPlay.Enabled  = false;

            // Tipo de grafo
            Label sep5 = new Label { Text = "|", ForeColor = Color.FromArgb(80,80,110),
                AutoSize = true, Margin = new Padding(6,8,6,0), Font = new Font("Segoe UI",14f) };
            cmbTipoGrafo = new ComboBox
            {
                Items = { "No dirigido", "Dirigido" }, SelectedIndex = 0,
                Width = 140, Margin = new Padding(6,12,6,6),
                FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(50,50,70),
                ForeColor = Color.White, DropDownStyle = ComboBoxStyle.DropDownList
            };
            cmbTipoGrafo.SelectedIndexChanged += (s,e) => { esGrafoDirigido = cmbTipoGrafo.SelectedIndex==1; panelCanvas.Invalidate(); };

            var fl = new FlowLayoutPanel {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                AutoSize = false,
                AutoScroll = true,
                BackColor = Color.Transparent,
                Padding = new Padding(6, 8, 6, 8)
            };
            fl.Controls.AddRange(new Control[]{
                btnAgregarNodo,btnAgregarArista,btnMover,btnEliminar,sep1,
                btnBFS,btnDFS,sep2,
                btnIniciarRecorrido,sep3,
                lblVelLbl,trkVelocidad,lblVelocidad,sep4,
                btnPaso,btnPlay,btnReset,sep5,
                btnEjemplo,btnLimpiar,cmbTipoGrafo
            });
            panelToolbar.Controls.Add(fl);

            // ── Canvas ─────────────────────────────────────────────────────
            panelCanvas = new BufferedPanel
            {
                BackColor = Color.FromArgb(18, 18, 30),
                Cursor    = Cursors.Cross
            };
            panelCanvas.Paint      += PanelCanvas_Paint;
            panelCanvas.MouseDown  += PanelCanvas_MouseDown;
            panelCanvas.MouseMove  += PanelCanvas_MouseMove;
            panelCanvas.MouseUp    += PanelCanvas_MouseUp;
            // panelCanvas es BufferedPanel, ya con DoubleBuffered activado

            // ── Sidebar derecho ─────────────────────────────────────────────
            panelSidebar = new Panel
            {
                Width     = 300,
                Dock      = DockStyle.Right,
                BackColor = Color.FromArgb(22, 22, 38),
                Padding   = new Padding(10)
            };

            lblEstructuraTitulo = new Label
            {
                Text      = "Cola (BFS)",
                Font      = new Font("Segoe UI",9f,FontStyle.Bold),
                ForeColor = Color.FromArgb(150,180,255),
                Dock      = DockStyle.Top,
                Height    = 22
            };

            lstCola = new ListBox
            {
                Height    = 120,
                Dock      = DockStyle.Top,
                BackColor = Color.FromArgb(30,30,50),
                ForeColor = Color.FromArgb(130,200,255),
                BorderStyle=BorderStyle.None,
                Font      = new Font("Consolas",9f)
            };

            Label lblVisLbl = new Label
            {
                Text      = "Visitados",
                Font      = new Font("Segoe UI",9f,FontStyle.Bold),
                ForeColor = Color.FromArgb(100,220,160),
                Dock      = DockStyle.Top,
                Height    = 22
            };

            lstVisitados = new ListBox
            {
                Height    = 90,
                Dock      = DockStyle.Top,
                BackColor = Color.FromArgb(30,30,50),
                ForeColor = Color.FromArgb(100,220,160),
                BorderStyle=BorderStyle.None,
                Font      = new Font("Consolas",9f)
            };

            Label lblLogLbl = new Label
            {
                Text      = "Log de ejecución",
                Font      = new Font("Segoe UI",9f,FontStyle.Bold),
                ForeColor = Color.Silver,
                Dock      = DockStyle.Top,
                Height    = 22
            };

            lstLog = new ListBox
            {
                Dock       = DockStyle.Fill,
                BackColor  = Color.FromArgb(15,15,28),
                ForeColor  = Color.Silver,
                BorderStyle= BorderStyle.None,
                Font       = new Font("Consolas",8.5f),
                DrawMode   = DrawMode.OwnerDrawFixed,
                ItemHeight = 18
            };
            lstLog.DrawItem += LstLog_DrawItem;

            // Agregar en orden INVERSO por Dock.Top
            panelSidebar.Controls.Add(lstLog);
            panelSidebar.Controls.Add(lblLogLbl);
            panelSidebar.Controls.Add(lstVisitados);
            panelSidebar.Controls.Add(lblVisLbl);
            panelSidebar.Controls.Add(lstCola);
            panelSidebar.Controls.Add(lblEstructuraTitulo);

            // ── Barra inferior de estado ────────────────────────────────────
            panelBotones = new Panel
            {
                Dock      = DockStyle.Bottom,
                Height    = 36,
                BackColor = Color.FromArgb(22,22,38),
                Padding   = new Padding(10,8,10,4)
            };
            lblInfo = new Label
            {
                Text      = "Modo: Agregar Nodo  |  Haz clic en el canvas para agregar nodos",
                ForeColor = Color.Silver,
                AutoSize  = true,
                Font      = new Font("Segoe UI",8.5f)
            };
            panelBotones.Controls.Add(lblInfo);

            // ── Ensamble del formulario ─────────────────────────────────────
            this.Controls.Add(panelCanvas);
            this.Controls.Add(panelSidebar);
            this.Controls.Add(panelBotones);
            this.Controls.Add(panelToolbar);
            panelCanvas.Dock = DockStyle.Fill;

            // ── Eventos de botones ──────────────────────────────────────────
            btnAgregarNodo  .Click += (s,e) => SetModo(ModoEdicion.AgregarNodo);
            btnAgregarArista.Click += (s,e) => SetModo(ModoEdicion.AgregarArista);
            btnMover        .Click += (s,e) => SetModo(ModoEdicion.Mover);
            btnEliminar     .Click += (s,e) => SetModo(ModoEdicion.Eliminar);

            btnBFS.Click += (s,e) => SeleccionarBusqueda(TipoBusqueda.BFS);
            btnDFS.Click += (s,e) => SeleccionarBusqueda(TipoBusqueda.DFS);

            btnReset .Click += (s,e) => ResetAlgoritmo();
            btnEjemplo.Click+= (s,e) => CargarEjemplo();
            btnLimpiar.Click += (s,e) => LimpiarTodo();
            btnPaso  .Click += (s,e) => EjecutarPaso();
            btnPlay  .Click += (s,e) => TogglePlay();

            ActualizarBotonesEdicion();
        }

        // ════════════════════════════════════════════════════════════════════
        //  SELECCIÓN DE ALGORITMO Y BOTÓN INICIAR
        // ════════════════════════════════════════════════════════════════════
        private void SeleccionarBusqueda(TipoBusqueda tipo)
        {
            busquedaSeleccionada = tipo;

            // Resaltar botón activo
            btnBFS.BackColor = tipo == TipoBusqueda.BFS
                ? Color.FromArgb(30, 100, 200)
                : Color.FromArgb(80, 80, 110);
            btnDFS.BackColor = tipo == TipoBusqueda.DFS
                ? Color.FromArgb(140, 60, 180)
                : Color.FromArgb(80, 80, 110);

            // Activar botón de iniciar si hay nodos
            ActualizarBotonIniciar();

            AgregarLog($"Búsqueda seleccionada: {tipo}", Color.Gold);
            ActualizarInfo($"Búsqueda: {tipo} seleccionada — Presiona 'INICIAR RECORRIDO'");
        }

        private void ActualizarBotonIniciar()
        {
            bool puedeIniciar = busquedaSeleccionada != TipoBusqueda.Ninguna
                                && nodos.Count > 0
                                && !algoritmoActivo;

            btnIniciarRecorrido.Enabled  = puedeIniciar;
            btnIniciarRecorrido.BackColor = puedeIniciar
                ? (busquedaSeleccionada == TipoBusqueda.BFS
                    ? Color.FromArgb(30, 120, 220)
                    : Color.FromArgb(140, 60, 180))
                : Color.FromArgb(50, 50, 50);
            btnIniciarRecorrido.ForeColor = puedeIniciar ? Color.White : Color.FromArgb(100, 100, 100);
            btnIniciarRecorrido.FlatAppearance.BorderColor = puedeIniciar
                ? (busquedaSeleccionada == TipoBusqueda.BFS
                    ? Color.FromArgb(60, 160, 255)
                    : Color.FromArgb(180, 80, 220))
                : Color.FromArgb(70, 70, 70);
            btnIniciarRecorrido.Text = puedeIniciar
                ? $"▶  INICIAR {busquedaSeleccionada}"
                : "▶  INICIAR RECORRIDO";
        }

        private void IniciarRecorrido()
        {
            if (busquedaSeleccionada == TipoBusqueda.Ninguna || nodos.Count == 0) return;
            ResetAlgoritmo();
            algoritmoActivo = true;
            ActualizarBotonIniciar();
            btnPaso.Enabled = true;
            btnPlay.Enabled = true;

            if (busquedaSeleccionada == TipoBusqueda.BFS) PrepararBFS();
            else PrepararDFS();
        }

        // ════════════════════════════════════════════════════════════════════
        //  PREPARACIÓN BFS / DFS (lista de pasos)
        // ════════════════════════════════════════════════════════════════════
        private void PrepararBFS()
        {
            pasos.Clear();
            lblEstructuraTitulo.Text = "Cola (BFS)";
            var adj     = ConstruirAdyacencia();
            var visited = new HashSet<int>();
            var queue   = new Queue<int>();
            int startId = nodos.Min(n => n.Id);

            pasos.Enqueue(() =>
            {
                SetEstadoNodo(startId, EstadoNodo.Inicio);
                visited.Add(startId);
                queue.Enqueue(startId);
                AgregarLog($"BFS: inicio en N{startId}", Color.Gold);
                ActualizarSidebar(queue.ToList(), visited.ToList());
                ActualizarInfo($"BFS — Nodo inicial: N{startId}");
            });

            // Generar todos los pasos de BFS
            var qCopy   = new Queue<int>();
            var vCopy   = new HashSet<int>();
            qCopy.Enqueue(startId);
            vCopy.Add(startId);

            while (qCopy.Count > 0)
            {
                int cur = qCopy.Dequeue();
                int capturedCur = cur;

                pasos.Enqueue(() =>
                {
                    SetEstadoNodo(capturedCur, EstadoNodo.Actual);
                    AgregarLog($"  Procesando: N{capturedCur}", Color.DeepSkyBlue);
                    ActualizarInfo($"BFS — Procesando nodo N{capturedCur}");
                });

                var neighbors = adj.ContainsKey(cur) ? adj[cur] : new List<int>();
                foreach (int nb in neighbors)
                {
                    if (!vCopy.Contains(nb))
                    {
                        vCopy.Add(nb);
                        qCopy.Enqueue(nb);
                        int capturedNb = nb;
                        var qSnap      = qCopy.ToList();
                        var vSnap      = vCopy.ToList();

                        pasos.Enqueue(() =>
                        {
                            SetEstadoNodo(capturedNb, EstadoNodo.EnCola);
                            MarcarArista(capturedCur, capturedNb, true);
                            visited.Add(capturedNb);
                            queue.Enqueue(capturedNb);
                            AgregarLog($"    → Descubierto N{capturedNb}", Color.LimeGreen);
                            ActualizarSidebar(queue.ToList(), visited.ToList());
                            ActualizarInfo($"BFS — N{capturedNb} añadido a la cola");
                        });
                    }
                }

                int finalCur = cur;
                pasos.Enqueue(() =>
                {
                    var n = nodos.FirstOrDefault(x => x.Id == finalCur);
                    if (n != null && n.Estado == EstadoNodo.Actual)
                        SetEstadoNodo(finalCur, EstadoNodo.Visitado);
                    queue.Clear();
                    queue.Enqueue(0); // actualizar visualización
                    ActualizarSidebar(queue.ToList(), visited.ToList());
                });
            }

            pasos.Enqueue(() =>
            {
                // Marcar todos visitados
                foreach (var n in nodos)
                    if (n.Estado == EstadoNodo.EnCola || n.Estado == EstadoNodo.Actual)
                        n.Estado = EstadoNodo.Visitado;
                panelCanvas.Invalidate();
                AgregarLog("BFS completado ✓", Color.LimeGreen);
                ActualizarInfo("BFS completado");
                FinalizarAlgoritmo();
            });

            modoPaso  = true;
            AgregarLog($"BFS preparado — {pasos.Count} pasos", Color.CornflowerBlue);
        }

        private void PrepararDFS()
        {
            pasos.Clear();
            lblEstructuraTitulo.Text = "Pila (DFS)";
            var adj     = ConstruirAdyacencia();
            var visited = new HashSet<int>();
            var stack   = new Stack<int>();
            int startId = nodos.Min(n => n.Id);

            // Generar pasos de DFS iterativo
            var vCopy   = new HashSet<int>();
            var sCopy   = new Stack<int>();
            sCopy.Push(startId);

            pasos.Enqueue(() =>
            {
                stack.Push(startId);
                SetEstadoNodo(startId, EstadoNodo.EnCola);
                AgregarLog($"DFS: inicio en N{startId}", Color.Gold);
                ActualizarSidebar(stack.ToList(), visited.ToList());
                ActualizarInfo($"DFS — Nodo inicial: N{startId}");
            });

            int? prevNode = null;
            while (sCopy.Count > 0)
            {
                int cur = sCopy.Pop();
                if (vCopy.Contains(cur)) { continue; }
                vCopy.Add(cur);
                int capturedCur = cur;
                int? capturedPrev = prevNode;

                pasos.Enqueue(() =>
                {
                    if (capturedPrev.HasValue) MarcarArista(capturedPrev.Value, capturedCur, true);
                    SetEstadoNodo(capturedCur, EstadoNodo.Actual);
                    visited.Add(capturedCur);
                    AgregarLog($"  Explorando: N{capturedCur}", Color.DeepSkyBlue);
                    ActualizarInfo($"DFS — Explorando nodo N{capturedCur}");
                    ActualizarSidebar(stack.ToList(), visited.ToList());
                });

                var neighbors = adj.ContainsKey(cur)
                    ? adj[cur].Where(n => !vCopy.Contains(n)).Reverse().ToList()
                    : new List<int>();

                foreach (int nb in neighbors)
                {
                    sCopy.Push(nb);
                    int capturedNb = nb;

                    pasos.Enqueue(() =>
                    {
                        SetEstadoNodo(capturedNb, EstadoNodo.EnCola);
                        stack.Push(capturedNb);
                        AgregarLog($"    → En pila: N{capturedNb}", Color.LimeGreen);
                        ActualizarSidebar(stack.ToList(), visited.ToList());
                        ActualizarInfo($"DFS — N{capturedNb} apilado");
                    });
                }

                int fCur = cur;
                pasos.Enqueue(() =>
                {
                    var n = nodos.FirstOrDefault(x => x.Id == fCur);
                    if (n != null && n.Estado == EstadoNodo.Actual)
                        SetEstadoNodo(fCur, EstadoNodo.Visitado);
                });

                prevNode = cur;
            }

            pasos.Enqueue(() =>
            {
                foreach (var n in nodos)
                    if (n.Estado == EstadoNodo.EnCola || n.Estado == EstadoNodo.Actual)
                        n.Estado = EstadoNodo.Visitado;
                panelCanvas.Invalidate();
                AgregarLog("DFS completado ✓", Color.LimeGreen);
                ActualizarInfo("DFS completado");
                FinalizarAlgoritmo();
            });

            modoPaso = true;
            AgregarLog($"DFS preparado — {pasos.Count} pasos", Color.MediumPurple);
        }

        // ════════════════════════════════════════════════════════════════════
        //  CONTROL DE EJECUCIÓN
        // ════════════════════════════════════════════════════════════════════
        private void EjecutarPaso()
        {
            if (!modoPaso || pasos.Count == 0) return;
            if (InvokeRequired) { Invoke(new Action(EjecutarPaso)); return; }
            var paso = pasos.Dequeue();
            paso();
            panelCanvas.Invalidate();
            if (pasos.Count == 0) FinalizarAlgoritmo();
        }

        private bool playActivo = false;
        private System.Windows.Forms.Timer timerPlay;

        private void TogglePlay()
        {
            if (!playActivo) IniciarPlay();
            else DetenerPlay();
        }

        private void IniciarPlay()
        {
            if (!modoPaso || pasos.Count == 0) return;
            playActivo       = true;
            btnPlay.Text     = "⏸ Pause";
            btnPaso.Enabled  = false;
            timerPlay        = new System.Windows.Forms.Timer { Interval = velocidadMs };
            timerPlay.Tick  += (s,e) =>
            {
                if (pasos.Count > 0) EjecutarPaso();
                else { DetenerPlay(); FinalizarAlgoritmo(); }
            };
            timerPlay.Start();
        }

        private void DetenerPlay()
        {
            playActivo       = false;
            btnPlay.Text     = "▶ Play";
            btnPaso.Enabled  = algoritmoActivo && pasos.Count > 0;
            timerPlay?.Stop();
            timerPlay?.Dispose();
        }

        private void FinalizarAlgoritmo()
        {
            if (InvokeRequired) { Invoke(new Action(FinalizarAlgoritmo)); return; }
            algoritmoActivo  = false;
            modoPaso         = false;
            btnPaso.Enabled  = false;
            btnPlay.Enabled  = false;
            DetenerPlay();
            ActualizarBotonIniciar();
        }

        private void ResetAlgoritmo()
        {
            DetenerPlay();
            pasos.Clear();
            algoritmoActivo = false;
            modoPaso        = false;
            cts?.Cancel();
            nodos.ForEach(n => n.Estado = EstadoNodo.Normal);
            aristas.ForEach(a => a.Resaltada = false);
            lstCola.Items.Clear();
            lstVisitados.Items.Clear();
            btnPaso.Enabled = false;
            btnPlay.Enabled = false;
            btnPlay.Text    = "▶ Play";
            ActualizarBotonIniciar();
            panelCanvas.Invalidate();
            AgregarLog("Algoritmo reiniciado", Color.Orange);
        }

        // ════════════════════════════════════════════════════════════════════
        //  DIBUJADO DEL GRAFO
        // ════════════════════════════════════════════════════════════════════
        private void PanelCanvas_Paint(object sender, PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode      = SmoothingMode.AntiAlias;
            g.TextRenderingHint  = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            DibujarCuadricula(g);
            DibujarAristas(g);
            if (nodoOrigenArista != null) DibujarPreviewArista(g);
            DibujarNodos(g);
        }

        private void DibujarCuadricula(Graphics g)
        {
            using var p = new Pen(Color.FromArgb(28, 28, 48), 1f);
            for (int x = 0; x < panelCanvas.Width; x += 40)
                g.DrawLine(p, x, 0, x, panelCanvas.Height);
            for (int y = 0; y < panelCanvas.Height; y += 40)
                g.DrawLine(p, 0, y, panelCanvas.Width, y);
        }

        private void DibujarAristas(Graphics g)
        {
            foreach (var a in aristas)
            {
                var desde = nodos.FirstOrDefault(n => n.Id == a.Desde);
                var hasta = nodos.FirstOrDefault(n => n.Id == a.Hasta);
                if (desde == null || hasta == null) continue;

                float dx   = hasta.X - desde.X, dy = hasta.Y - desde.Y;
                float len  = (float)Math.Sqrt(dx*dx + dy*dy);
                if (len < 1f) continue;
                float ux   = dx/len, uy = dy/len;

                float sx = desde.X + ux*Nodo.Radio;
                float sy = desde.Y + uy*Nodo.Radio;
                float ex = hasta.X - ux*(Nodo.Radio+2);
                float ey = hasta.Y - uy*(Nodo.Radio+2);

                Color color = a.Resaltada ? Color.FromArgb(50,220,140) : Color.FromArgb(80,80,120);
                float ancho = a.Resaltada ? 3f : 1.5f;

                using var pen = new Pen(color, ancho);
                g.DrawLine(pen, sx, sy, ex, ey);

                if (esGrafoDirigido)
                    DibujarFlecha(g, new PointF(sx,sy), new PointF(ex,ey), color, ancho);
            }
        }

        private void DibujarFlecha(Graphics g, PointF from, PointF to, Color color, float ancho)
        {
            float dx    = to.X-from.X, dy = to.Y-from.Y;
            float ang   = (float)Math.Atan2(dy,dx);
            float sz    = 12f;
            PointF p1   = new PointF(to.X-sz*(float)Math.Cos(ang-0.45f), to.Y-sz*(float)Math.Sin(ang-0.45f));
            PointF p2   = new PointF(to.X-sz*(float)Math.Cos(ang+0.45f), to.Y-sz*(float)Math.Sin(ang+0.45f));
            using var brush = new SolidBrush(color);
            g.FillPolygon(brush, new[] { to, p1, p2 });
        }

        private void DibujarPreviewArista(Graphics g)
        {
            var mp = panelCanvas.PointToClient(Cursor.Position);
            using var pen = new Pen(Color.FromArgb(100,100,220,255), 1.5f) { DashStyle = DashStyle.Dash };
            g.DrawLine(pen, nodoOrigenArista.X, nodoOrigenArista.Y, mp.X, mp.Y);
        }

        private void DibujarNodos(Graphics g)
        {
            foreach (var n in nodos)
            {
                (Color fill, Color stroke, Color text) = ObtenerColoresNodo(n.Estado);

                // Sombra
                using var shadow = new SolidBrush(Color.FromArgb(60,0,0,0));
                g.FillEllipse(shadow, n.X-Nodo.Radio+2, n.Y-Nodo.Radio+3, Nodo.Radio*2, Nodo.Radio*2);

                // Cuerpo
                using var fb = new SolidBrush(fill);
                g.FillEllipse(fb, n.Bounds);

                // Borde
                using var pen = new Pen(stroke, n.Estado==EstadoNodo.Actual ? 3f : 1.8f);
                g.DrawEllipse(pen, n.Bounds);

                // Texto
                using var tf = new SolidBrush(text);
                using var font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                var sf = new StringFormat { Alignment=StringAlignment.Center, LineAlignment=StringAlignment.Center };
                g.DrawString($"N{n.Id}", font, tf, new RectangleF(n.X-Nodo.Radio, n.Y-Nodo.Radio, Nodo.Radio*2, Nodo.Radio*2), sf);
            }
        }

        private (Color fill, Color stroke, Color text) ObtenerColoresNodo(EstadoNodo estado)
        {
            return estado switch
            {
                EstadoNodo.Inicio   => (Color.FromArgb(230,160,30),  Color.FromArgb(180,120,10),  Color.White),
                EstadoNodo.Actual   => (Color.FromArgb(220,80,50),   Color.FromArgb(180,40,20),   Color.White),
                EstadoNodo.EnCola   => (Color.FromArgb(130,100,210), Color.FromArgb(90,60,170),   Color.White),
                EstadoNodo.Visitado => (Color.FromArgb(30,170,110),  Color.FromArgb(10,120,80),   Color.White),
                _                   => (Color.FromArgb(40,100,190),  Color.FromArgb(20,70,150),   Color.White),
            };
        }

        // ════════════════════════════════════════════════════════════════════
        //  EVENTOS DEL CANVAS
        // ════════════════════════════════════════════════════════════════════
        private void PanelCanvas_MouseDown(object sender, MouseEventArgs e)
        {
            float x = e.X, y = e.Y;

            switch (modoActual)
            {
                case ModoEdicion.AgregarNodo:
                    if (NodoEn(x, y) == null) AgregarNodo(x, y);
                    break;
                case ModoEdicion.AgregarArista:
                    var n = NodoEn(x, y);
                    if (n != null)
                    {
                        if (nodoOrigenArista == null) { nodoOrigenArista = n; AgregarLog($"Arista desde N{n.Id}", Color.SkyBlue); }
                        else if (n.Id != nodoOrigenArista.Id)
                        {
                            if (!aristas.Any(a => a.Desde==nodoOrigenArista.Id && a.Hasta==n.Id))
                            {
                                aristas.Add(new Arista(nodoOrigenArista.Id, n.Id));
                                AgregarLog($"Arista: N{nodoOrigenArista.Id} → N{n.Id}", Color.LightGreen);
                            }
                            nodoOrigenArista = null;
                        }
                    }
                    break;
                case ModoEdicion.Mover:
                    nodoDragging = NodoEn(x, y);
                    if (nodoDragging != null)
                    {
                        dragOffset   = new PointF(x-nodoDragging.X, y-nodoDragging.Y);
                        panelCanvas.Cursor = Cursors.SizeAll;
                    }
                    break;
                case ModoEdicion.Eliminar:
                    var nd = NodoEn(x, y);
                    if (nd != null)
                    {
                        nodos.RemoveAll(nn => nn.Id == nd.Id);
                        aristas.RemoveAll(a => a.Desde==nd.Id || a.Hasta==nd.Id);
                        AgregarLog($"Nodo N{nd.Id} eliminado", Color.Orange);
                        ResetAlgoritmo();
                    }
                    else
                    {
                        var ai = AristaEn(x, y);
                        if (ai >= 0) { var a = aristas[ai]; aristas.RemoveAt(ai); AgregarLog($"Arista N{a.Desde}→N{a.Hasta} eliminada", Color.Orange); }
                    }
                    break;
            }
            ActualizarBotonIniciar();
            panelCanvas.Invalidate();
        }

        private void PanelCanvas_MouseMove(object sender, MouseEventArgs e)
        {
            if (nodoDragging != null)
            {
                nodoDragging.X = e.X - dragOffset.X;
                nodoDragging.Y = e.Y - dragOffset.Y;
                panelCanvas.Invalidate();
            }
            else if (modoActual == ModoEdicion.AgregarArista && nodoOrigenArista != null)
                panelCanvas.Invalidate();
        }

        private void PanelCanvas_MouseUp(object sender, MouseEventArgs e)
        {
            if (nodoDragging != null)
            {
                nodoDragging = null;
                panelCanvas.Cursor = Cursors.Default;
            }
        }

        // ════════════════════════════════════════════════════════════════════
        //  UTILIDADES
        // ════════════════════════════════════════════════════════════════════
        private void AgregarNodo(float x, float y)
        {
            nodos.Add(new Nodo(nextId++, x, y));
            AgregarLog($"Nodo N{nextId-1} agregado");
        }

        private Nodo NodoEn(float x, float y) => nodos.FirstOrDefault(n => n.Contiene(x, y));

        private int AristaEn(float x, float y)
        {
            for (int i = aristas.Count-1; i >= 0; i--)
            {
                var a    = aristas[i];
                var desde = nodos.FirstOrDefault(n=>n.Id==a.Desde);
                var hasta = nodos.FirstOrDefault(n=>n.Id==a.Hasta);
                if (desde==null||hasta==null) continue;
                float dx = hasta.X-desde.X, dy = hasta.Y-desde.Y;
                float len= (float)Math.Sqrt(dx*dx+dy*dy);
                if (len < 1) continue;
                float t  = ((x-desde.X)*dx+(y-desde.Y)*dy)/(len*len);
                if (t<0||t>1) continue;
                float px = desde.X+t*dx, py = desde.Y+t*dy;
                if (Math.Sqrt(Math.Pow(x-px,2)+Math.Pow(y-py,2)) < 8) return i;
            }
            return -1;
        }

        private Dictionary<int,List<int>> ConstruirAdyacencia()
        {
            var adj = new Dictionary<int,List<int>>();
            foreach (var n in nodos) adj[n.Id] = new List<int>();
            foreach (var a in aristas)
            {
                if (!adj.ContainsKey(a.Desde)) adj[a.Desde] = new List<int>();
                adj[a.Desde].Add(a.Hasta);
                if (!esGrafoDirigido)
                {
                    if (!adj.ContainsKey(a.Hasta)) adj[a.Hasta] = new List<int>();
                    adj[a.Hasta].Add(a.Desde);
                }
            }
            return adj;
        }

        private void SetEstadoNodo(int id, EstadoNodo estado)
        {
            var n = nodos.FirstOrDefault(x => x.Id == id);
            if (n != null) n.Estado = estado;
            panelCanvas.Invalidate();
        }

        private void MarcarArista(int desde, int hasta, bool v)
        {
            foreach (var a in aristas)
                if ((a.Desde==desde&&a.Hasta==hasta)||(!esGrafoDirigido&&a.Desde==hasta&&a.Hasta==desde))
                    a.Resaltada = v;
            panelCanvas.Invalidate();
        }

        private void ActualizarSidebar(List<int> cola, List<int> visitados)
        {
            lstCola.Items.Clear();
            foreach (var id in cola) lstCola.Items.Add($"  N{id}");
            lstVisitados.Items.Clear();
            foreach (var id in visitados) lstVisitados.Items.Add($"  N{id}");
        }

        private void AgregarLog(string msg, Color? color = null)
        {
            if (InvokeRequired) { Invoke(new Action(() => AgregarLog(msg, color))); return; }
            lstLog.Items.Add(new LogEntry { Texto = msg, Color = color ?? Color.Silver });
            lstLog.SelectedIndex = lstLog.Items.Count - 1;
            lstLog.ClearSelected();
        }

        private void ActualizarInfo(string msg) => lblInfo.Text = msg;

        private void ActualizarVelocidad()
        {
            int[] delays = { 800, 600, 400, 200, 80 };
            velocidadMs            = delays[trkVelocidad.Value-1];
            lblVelocidad.Text      = $"×{trkVelocidad.Value}";
            if (timerPlay != null && timerPlay.Enabled)
                timerPlay.Interval = velocidadMs;
        }

        private void SetModo(ModoEdicion m)
        {
            modoActual       = m;
            nodoOrigenArista = null;
            nodoDragging     = null;
            panelCanvas.Cursor = m == ModoEdicion.Mover ? Cursors.Hand : Cursors.Cross;
            ActualizarBotonesEdicion();
            var nombres = new[]{"Agregar Nodo","Agregar Arista","Mover","Eliminar"};
            ActualizarInfo($"Modo: {nombres[(int)m]}");
        }

        private void ActualizarBotonesEdicion()
        {
            var botones = new[]{ btnAgregarNodo, btnAgregarArista, btnMover, btnEliminar };
            var modos   = new[]{ ModoEdicion.AgregarNodo, ModoEdicion.AgregarArista, ModoEdicion.Mover, ModoEdicion.Eliminar };
            for (int i=0; i<botones.Length; i++)
                botones[i].BackColor = modos[i]==modoActual ? Color.FromArgb(60,100,180) : Color.FromArgb(80,80,110);
        }

        private void CargarEjemplo()
        {
            LimpiarTodo();
            int W = panelCanvas.Width, H = panelCanvas.Height;
            float cx = W/2f, cy = H/2f;
            var pos = new List<(float x, float y)>() {
                (cx,      cy-150f),  // N0
                (cx-140f, cy-60f),   // N1
                (cx+140f, cy-60f),   // N2
                (cx-190f, cy+70f),   // N3
                (cx-60f,  cy+70f),   // N4
                (cx+60f,  cy+70f),   // N5
                (cx+190f, cy+70f)    // N6
            };
            foreach (var (x,y) in pos) AgregarNodo(x, y);
            var edges = new List<int[]>() {
                new int[] {0,1}, new int[] {0,2}, new int[] {1,3}, new int[] {1,4},
                new int[] {2,5}, new int[] {2,6}, new int[] {3,4}, new int[] {5,6}
            };
            foreach (var e in edges) aristas.Add(new Arista(e[0], e[1]));
            AgregarLog("Grafo de ejemplo cargado (7 nodos, 8 aristas)", Color.Gold);
            ActualizarBotonIniciar();
            panelCanvas.Invalidate();
        }

        private void LimpiarTodo()
        {
            ResetAlgoritmo();
            nodos.Clear(); aristas.Clear(); nextId = 0;
            lstLog.Items.Clear();
            busquedaSeleccionada = TipoBusqueda.Ninguna;
            btnBFS.BackColor = btnDFS.BackColor = Color.FromArgb(80,80,110);
            ActualizarBotonIniciar();
            AgregarLog("Canvas limpiado", Color.Orange);
            panelCanvas.Invalidate();
        }

        // ── Log con colores ─────────────────────────────────────────────────
        private class LogEntry { public string Texto; public Color Color; public override string ToString() => Texto; }

        private void LstLog_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            e.DrawBackground();
            var item  = lstLog.Items[e.Index] as LogEntry;
            var color = item?.Color ?? Color.Silver;
            using var brush = new SolidBrush(color);
            e.Graphics.DrawString(item?.Texto ?? "", e.Font, brush, e.Bounds.X+2, e.Bounds.Y+1);
        }

        private Button CrearBotonToolbar(string texto, Color bgColor)
        {
            var width = Math.Min(220, 80 + texto.Length * 8);
            var b = new Button
            {
                Text      = texto,
                Size      = new Size(width, 36),
                Margin    = new Padding(6,4,6,4),
                FlatStyle = FlatStyle.Flat,
                BackColor = bgColor,
                ForeColor = Color.White,
                Font      = new Font("Segoe UI",9f,FontStyle.Bold),
                Cursor    = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(60,60,90);
            b.FlatAppearance.BorderSize  = 1;
            return b;
        }
    }
}
