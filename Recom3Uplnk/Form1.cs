using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Recom3Uplnk
{
    public sealed class Form1 : Form
    {
        private readonly CommManager api = new CommManager();
        private readonly TextBox email = new TextBox();
        private readonly TextBox password = new TextBox { UseSystemPasswordChar = true };
        private readonly Label status;
        private readonly Button login, sync;
        private bool busy;

        public Form1()
        {
            Text = "Recom3 Uplink Community 1.0";
            Icon = Properties.Resources.ic_launcher;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            Font = new Font("Segoe UI", 10);
            BackColor = Color.White;
            ForeColor = Color.FromArgb(26, 49, 65);
            ClientSize = new Size(600, 472);
            AddLabel("RECOM3    /    COMMUNITY", 28, 23, 300, 24).ForeColor = Color.Teal;
            AddLabel("Uplink", 26, 48, 260, 55).Font = new Font(Font.FontFamily, 25, FontStyle.Bold);
            Controls.Add(new PictureBox { Image = Properties.Resources.jet_goggle, SizeMode = PictureBoxSizeMode.Zoom,
                Bounds = new Rectangle(350, 16, 215, 83) });
            AddLabel("Connect a Jet or Snow2 by USB. Local tools work without an account.", 28, 112, 550, 28);
            ActionButton("Export GPX", 30, 149, 166, (s,e) => Run(false, false));
            ActionButton("Back up maps", 211, 149, 174, (s,e) => Run(true, false));
            ActionButton("Open folder", 400, 149, 170, (s,e) => {
                try { Directory.CreateDirectory(FileManager.Root); Process.Start("explorer.exe", "\"" + FileManager.Root + "\""); }
                catch (Exception) { status.Text = "Could not open the local folder."; }
            });
            AddLabel("Recom3 account", 28, 215, 320, 28).Font = new Font(Font, FontStyle.Bold);
            AddLabel("Email", 28, 247, 215, 22);
            AddLabel("Password", 256, 247, 180, 22);
            email.SetBounds(30, 271, 214, 27);
            password.SetBounds(258, 271, 179, 27);
            Controls.AddRange(new Control[] { email, password });
            login = ActionButton("Sign in", 450, 265, 120, SignIn);
            AcceptButton = login;
            sync = ActionButton("Sync activities", 30, 320, 166, (s,e) => Run(false, true));
            sync.Enabled = false;
            AddLabel("Uploads GPS tracks and device serial to your account.", 209, 321, 357, 48);
            status = AddLabel("Ready", 30, 392, 540, 66);
            status.BackColor = Color.FromArgb(235, 246, 245);
            status.Padding = new Padding(10);
            FormClosing += (s,e) => { if (busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true; };
            FormClosed += (s,e) => api.Dispose();
        }

        private Label AddLabel(string text, int x, int y, int width, int height)
        {
            var label = new Label { Text = text, Bounds = new Rectangle(x, y, width, height), UseMnemonic = false };
            Controls.Add(label);
            return label;
        }

        private Button ActionButton(string text, int x, int y, int width, EventHandler click)
        {
            var button = new Button { Text = text, Bounds = new Rectangle(x,y,width,40),
                BackColor = Color.FromArgb(16, 100, 105), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
            button.Click += click;
            Controls.Add(button);
            return button;
        }

        private void SetBusy(bool value)
        {
            busy = value;
            foreach (Control control in Controls)
                if (control is Button) control.Enabled = !busy;
            bool signedIn = api.Account != null;
            login.Text = signedIn ? "Sign out" : "Sign in";
            sync.Enabled = !busy && signedIn;
            email.Enabled = password.Enabled = !busy && !signedIn;
        }

        private async void SignIn(object sender, EventArgs e)
        {
            if (api.Account != null)
            {
                api.Logout();
                email.Clear();
                SetBusy(false);
                status.Text = "Signed out.";
                return;
            }
            if (string.IsNullOrWhiteSpace(email.Text) || password.Text.Length == 0)
            {
                status.Text = "Enter your email and password.";
                return;
            }
            SetBusy(true);
            status.Text = "Signing in…";
            try
            {
                await api.Login(email.Text, password.Text);
                status.Text = "Signed in. Select Sync activities to upload.";
            }
            catch (Exception) { status.Text = "Sign-in failed. Check your connection and account."; }
            finally { password.Clear(); SetBusy(false); }
        }

        private async void Run(bool maps, bool upload)
        {
            if (upload && MessageBox.Show(this, "Send all eligible activities, GPS locations and device serial to "
                + api.Account + " on Recom3?", "Sync activities", MessageBoxButtons.OKCancel,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.OK) return;
            SetBusy(true);
            status.Text = "Looking for device…";
            var progress = new Progress<string>(message => status.Text = message);
            try { status.Text = await Task.Run(() => FileManager.Run(maps, upload ? api : null, progress)); }
            catch (Exception)
            {
                status.Text = upload ? "Sync stopped. Check USB and network, then sign in again and retry."
                    : "Read failed. Check the USB connection, device files and free disk space.";
            }
            finally { SetBusy(false); }
        }
    }
}
