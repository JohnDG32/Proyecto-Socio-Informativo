namespace GrafoBFSDFS
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
                components.Dispose();
            base.Dispose(disposing);
        }

        // InitializeComponent se llama desde el constructor en Form1.cs
        // Toda la configuración de controles se realiza en ConfigurarUI()
        private void InitializeComponent()
        {
            this.SuspendLayout();
            this.Name = "Form1";
            this.ResumeLayout(false);
        }
    }
}
