using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace payroll
{
    static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            DatabaseHelper.InitializeDatabase();

            // Show login form
            using (LoginForm login = new LoginForm())
            {
                if (login.ShowDialog() != DialogResult.OK)
                    return; // user cancelled — exit app
            }

            Application.Run(new Form1());
        }
    }
}
