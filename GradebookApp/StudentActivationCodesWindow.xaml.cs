using System;
using System.Windows;

namespace GradebookApp
{
    public partial class StudentActivationCodesWindow : Window
    {
        public StudentActivationCodesWindow()
        {
            InitializeComponent();
        }

        private void CodesControl_CloseRequested(object? sender, EventArgs e)
        {
            Close();
        }
    }
}
