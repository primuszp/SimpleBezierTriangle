using OpenTK.GLControl;

namespace Camera
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && components != null)
                components.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            this.SuspendLayout();

            this.glControl.Dock     = System.Windows.Forms.DockStyle.Fill;
            this.glControl.Location = new System.Drawing.Point(0, 0);
            this.glControl.Name     = "glControl";
            this.glControl.Size     = new System.Drawing.Size(800, 600);
            this.glControl.TabIndex = 0;

            this.AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            this.AutoScaleMode       = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize          = new System.Drawing.Size(800, 600);
            this.Controls.Add(this.glControl);
            this.Name = "Form1";
            this.Text = "PN Bezier Triangle";

            this.ResumeLayout(false);
        }

        private GLControl glControl;
    }
}
