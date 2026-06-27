namespace HttpDebugger
{
    partial class MainForm
    {
        private System.ComponentModel.IContainer components = null;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        private void InitializeComponent()
        {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(MainForm));
            panelTop = new System.Windows.Forms.Panel();
            button1 = new System.Windows.Forms.Button();
            textBox1 = new System.Windows.Forms.TextBox();
            button2 = new System.Windows.Forms.Button();
            comboBox1 = new System.Windows.Forms.ComboBox();
            listViewPackets = new System.Windows.Forms.ListView();
            colNo = new System.Windows.Forms.ColumnHeader();
            colTime = new System.Windows.Forms.ColumnHeader();
            colProtocol = new System.Windows.Forms.ColumnHeader();
            colSource = new System.Windows.Forms.ColumnHeader();
            colDest = new System.Windows.Forms.ColumnHeader();
            colLength = new System.Windows.Forms.ColumnHeader();
            colInfo = new System.Windows.Forms.ColumnHeader();
            splitContainer = new System.Windows.Forms.SplitContainer();
            tabControl1 = new System.Windows.Forms.TabControl();
            tabPage1 = new System.Windows.Forms.TabPage();
            tabPage2 = new System.Windows.Forms.TabPage();
            tabPage3 = new System.Windows.Forms.TabPage();
            tabPage4 = new System.Windows.Forms.TabPage();
            tabPage5 = new System.Windows.Forms.TabPage();
            panelTop.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitContainer).BeginInit();
            splitContainer.Panel1.SuspendLayout();
            splitContainer.Panel2.SuspendLayout();
            splitContainer.SuspendLayout();
            tabControl1.SuspendLayout();
            SuspendLayout();
            // 
            // panelTop
            // 
            panelTop.Controls.Add(button1);
            panelTop.Controls.Add(textBox1);
            panelTop.Controls.Add(button2);
            panelTop.Controls.Add(comboBox1);
            panelTop.Dock = System.Windows.Forms.DockStyle.Top;
            panelTop.Location = new System.Drawing.Point(0, 0);
            panelTop.Name = "panelTop";
            panelTop.Size = new System.Drawing.Size(952, 40);
            panelTop.TabIndex = 0;
            // 
            // button1
            // 
            button1.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            button1.Location = new System.Drawing.Point(492, 8);
            button1.Name = "button1";
            button1.Size = new System.Drawing.Size(75, 23);
            button1.TabIndex = 0;
            button1.Text = "Browse...";
            button1.UseVisualStyleBackColor = true;
            // 
            // textBox1
            // 
            textBox1.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Left | System.Windows.Forms.AnchorStyles.Right;
            textBox1.Location = new System.Drawing.Point(8, 8);
            textBox1.Name = "textBox1";
            textBox1.Size = new System.Drawing.Size(478, 23);
            textBox1.TabIndex = 1;
            // 
            // button2
            // 
            button2.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            button2.Location = new System.Drawing.Point(766, 8);
            button2.Name = "button2";
            button2.Size = new System.Drawing.Size(75, 23);
            button2.TabIndex = 2;
            button2.Text = "Start";
            button2.UseVisualStyleBackColor = true;
            // 
            // comboBox1
            // 
            comboBox1.Anchor = System.Windows.Forms.AnchorStyles.Top | System.Windows.Forms.AnchorStyles.Right;
            comboBox1.DropDownStyle = System.Windows.Forms.ComboBoxStyle.DropDownList;
            comboBox1.FormattingEnabled = true;
            comboBox1.Location = new System.Drawing.Point(573, 8);
            comboBox1.Name = "comboBox1";
            comboBox1.Size = new System.Drawing.Size(187, 23);
            comboBox1.TabIndex = 3;
            // 
            // listViewPackets
            // 
            listViewPackets.Columns.AddRange(new System.Windows.Forms.ColumnHeader[] { colNo, colTime, colProtocol, colSource, colDest, colLength, colInfo });
            listViewPackets.Dock = System.Windows.Forms.DockStyle.Fill;
            listViewPackets.FullRowSelect = true;
            listViewPackets.GridLines = true;
            listViewPackets.Location = new System.Drawing.Point(0, 0);
            listViewPackets.MultiSelect = false;
            listViewPackets.Name = "listViewPackets";
            listViewPackets.Size = new System.Drawing.Size(952, 246);
            listViewPackets.TabIndex = 0;
            listViewPackets.UseCompatibleStateImageBehavior = false;
            listViewPackets.View = System.Windows.Forms.View.Details;
            listViewPackets.VirtualMode = true;
            // 
            // colNo
            // 
            colNo.Text = "No.";
            colNo.Width = 50;
            // 
            // colTime
            // 
            colTime.Text = "Time";
            colTime.Width = 100;
            // 
            // colProtocol
            // 
            colProtocol.Text = "Protocol";
            colProtocol.Width = 70;
            // 
            // colSource
            // 
            colSource.Text = "Source";
            colSource.Width = 190;
            // 
            // colDest
            // 
            colDest.Text = "Destination";
            colDest.Width = 190;
            // 
            // colLength
            // 
            colLength.Text = "Length";
            // 
            // colInfo
            // 
            colInfo.Text = "Info";
            colInfo.Width = 400;
            // 
            // splitContainer
            // 
            splitContainer.Dock = System.Windows.Forms.DockStyle.Fill;
            splitContainer.Location = new System.Drawing.Point(0, 40);
            splitContainer.Name = "splitContainer";
            splitContainer.Orientation = System.Windows.Forms.Orientation.Horizontal;
            // 
            // splitContainer.Panel1
            // 
            splitContainer.Panel1.Controls.Add(listViewPackets);
            // 
            // splitContainer.Panel2
            // 
            splitContainer.Panel2.Controls.Add(tabControl1);
            splitContainer.Size = new System.Drawing.Size(952, 422);
            splitContainer.SplitterDistance = 246;
            splitContainer.SplitterWidth = 5;
            splitContainer.TabIndex = 0;
            // 
            // tabControl1
            // 
            tabControl1.Controls.Add(tabPage1);
            tabControl1.Controls.Add(tabPage2);
            tabControl1.Controls.Add(tabPage3);
            tabControl1.Controls.Add(tabPage4);
            tabControl1.Controls.Add(tabPage5);
            tabControl1.Dock = System.Windows.Forms.DockStyle.Fill;
            tabControl1.Location = new System.Drawing.Point(0, 0);
            tabControl1.Name = "tabControl1";
            tabControl1.SelectedIndex = 0;
            tabControl1.Size = new System.Drawing.Size(952, 171);
            tabControl1.TabIndex = 0;
            // 
            // tabPage1
            // 
            tabPage1.Location = new System.Drawing.Point(4, 24);
            tabPage1.Name = "tabPage1";
            tabPage1.Padding = new System.Windows.Forms.Padding(3);
            tabPage1.Size = new System.Drawing.Size(944, 143);
            tabPage1.TabIndex = 0;
            tabPage1.Text = "Hex dump";
            tabPage1.UseVisualStyleBackColor = true;
            // 
            // tabPage2
            // 
            tabPage2.Location = new System.Drawing.Point(4, 24);
            tabPage2.Name = "tabPage2";
            tabPage2.Padding = new System.Windows.Forms.Padding(3);
            tabPage2.Size = new System.Drawing.Size(1096, 141);
            tabPage2.TabIndex = 1;
            tabPage2.Text = "Response";
            tabPage2.UseVisualStyleBackColor = true;
            // 
            // tabPage3
            // 
            tabPage3.Location = new System.Drawing.Point(4, 24);
            tabPage3.Name = "tabPage3";
            tabPage3.Padding = new System.Windows.Forms.Padding(3);
            tabPage3.Size = new System.Drawing.Size(1096, 141);
            tabPage3.TabIndex = 2;
            tabPage3.Text = "Raw";
            tabPage3.UseVisualStyleBackColor = true;
            // 
            // tabPage4
            // 
            tabPage4.Location = new System.Drawing.Point(4, 24);
            tabPage4.Name = "tabPage4";
            tabPage4.Padding = new System.Windows.Forms.Padding(3);
            tabPage4.Size = new System.Drawing.Size(1096, 141);
            tabPage4.TabIndex = 3;
            tabPage4.Text = "Timing";
            tabPage4.UseVisualStyleBackColor = true;
            // 
            // tabPage5
            // 
            tabPage5.Location = new System.Drawing.Point(4, 24);
            tabPage5.Name = "tabPage5";
            tabPage5.Padding = new System.Windows.Forms.Padding(3);
            tabPage5.Size = new System.Drawing.Size(1096, 141);
            tabPage5.TabIndex = 4;
            tabPage5.Text = "TLS info";
            tabPage5.UseVisualStyleBackColor = true;
            // 
            // MainForm
            // 
            AutoScaleDimensions = new System.Drawing.SizeF(7F, 15F);
            AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            ClientSize = new System.Drawing.Size(952, 462);
            Controls.Add(splitContainer);
            Controls.Add(panelTop);
            Icon = (System.Drawing.Icon)resources.GetObject("$this.Icon");
            MinimumSize = new System.Drawing.Size(800, 400);
            Name = "MainForm";
            Text = "Packet Debugger | by henixer | t.me/HunterSQrat";
            panelTop.ResumeLayout(false);
            panelTop.PerformLayout();
            splitContainer.Panel1.ResumeLayout(false);
            splitContainer.Panel2.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitContainer).EndInit();
            splitContainer.ResumeLayout(false);
            tabControl1.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private System.Windows.Forms.Panel panelTop;
        private System.Windows.Forms.Button button1;
        private System.Windows.Forms.TextBox textBox1;
        private System.Windows.Forms.Button button2;
        private System.Windows.Forms.ComboBox comboBox1;
        private System.Windows.Forms.ListView listViewPackets;
        private System.Windows.Forms.ColumnHeader colNo;
        private System.Windows.Forms.ColumnHeader colTime;
        private System.Windows.Forms.ColumnHeader colProtocol;
        private System.Windows.Forms.ColumnHeader colSource;
        private System.Windows.Forms.ColumnHeader colDest;
        private System.Windows.Forms.ColumnHeader colLength;
        private System.Windows.Forms.ColumnHeader colInfo;
        private System.Windows.Forms.SplitContainer splitContainer;
        public System.Windows.Forms.TabControl tabControl1;
        private System.Windows.Forms.TabPage tabPage1;
        private System.Windows.Forms.TabPage tabPage2;
        private System.Windows.Forms.TabPage tabPage3;
        private System.Windows.Forms.TabPage tabPage4;
        private System.Windows.Forms.TabPage tabPage5;
    }
}
