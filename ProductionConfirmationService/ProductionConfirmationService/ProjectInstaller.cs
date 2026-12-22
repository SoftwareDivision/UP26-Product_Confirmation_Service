using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration.Install;
using System.Diagnostics;
using System.Linq;
using System.ServiceProcess;
using System.Threading.Tasks;

namespace ProductionConfirmationService
{
    [RunInstaller(true)]
    public partial class ProjectInstaller : System.Configuration.Install.Installer
    {
        public ProjectInstaller()
        {
            InitializeComponent();

            ServiceProcessInstaller processInstaller = new ServiceProcessInstaller();
            ServiceInstaller serviceInstaller = new ServiceInstaller();

            // Service will run under system account
            processInstaller.Account = ServiceAccount.LocalSystem;

            // Service Information
            serviceInstaller.DisplayName = "ProductionConfirmationService";
            serviceInstaller.StartType = ServiceStartMode.Automatic;
            serviceInstaller.ServiceName = "ProductionConfirmationService";

            // Hook into AfterInstall to set recovery options
            serviceInstaller.AfterInstall += serviceProcessInstaller1_AfterInstall;

            Installers.Add(processInstaller);
            Installers.Add(serviceInstaller);
        }

        private void serviceProcessInstaller1_AfterInstall(object sender, InstallEventArgs e)
        {
            try
            {
                string serviceName = "ProductionConfirmationService";

                // Set recovery options: restart on all failures
                Process scFailure = new Process();
                scFailure.StartInfo.FileName = "sc.exe";
                scFailure.StartInfo.Arguments = $"failure \"{serviceName}\" reset= 0 actions= restart/60000/restart/60000/restart/60000";
                scFailure.StartInfo.UseShellExecute = false;
                scFailure.StartInfo.CreateNoWindow = true;
                scFailure.Start();
                scFailure.WaitForExit();

                // Enable "Allow service to interact with desktop"
                Process scDesktop = new Process();
                scDesktop.StartInfo.FileName = "sc.exe";
                scDesktop.StartInfo.Arguments = $"config \"{serviceName}\" type= own interact";
                scDesktop.StartInfo.UseShellExecute = false;
                scDesktop.StartInfo.CreateNoWindow = true;
                scDesktop.Start();
                scDesktop.WaitForExit();
            }
            catch (Exception ex)
            {
                // Optional: log to Event Viewer if needed
                // System.Diagnostics.EventLog.WriteEntry("MyService", "Service install config failed: " + ex.Message);
            }
        }

    }

}

