using HL7UtilV2;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ReportGeneratorEMRDataSet
{
    public partial class Form1 : Form
    {
        public Form1()
        {
            InitializeComponent();
        }

        private void folderBrowserButton_Click(object sender, EventArgs e)
        {
            ChooseFolder();
        }

        private void ChooseFolder()
        {
            if (folderBrowserDialog1.ShowDialog() == DialogResult.OK)
            {
                sourcePathTextBox.Text = folderBrowserDialog1.SelectedPath;
            }
        }

        private bool IsValidFolderPath()
        {
            if (Directory.Exists(sourcePathTextBox.Text.TrimEnd()))
            {
                return true;
            }
            return false;
        }

        private void generateReportButton_Click(object sender, EventArgs e)
        {
            if (IsValidFolderPath())
            {
                GenerateReportUsingFolderPath();
            }
        }

        private void EmrDataSetLogic(string sourcePath, string destinationPath, string processedDir, string[] fileNames)
        {
            Console.WriteLine($"The number of processors on this computer is {Environment.ProcessorCount}.");

            Parallel.ForEach(fileNames, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount*5 }, (currentFile) =>
            //foreach(string currentFile in fileNames)
            {
                byte[] fileBytes = File.ReadAllBytes(currentFile);
                string fileContents = new UTF8Encoding().GetString(fileBytes);
                string fileName = Path.GetFileName(currentFile);

                List<string> patientIds = new List<string>();

                var hl7Util = new HL7Util();

                List<string> hl7Segments = reportContentTextBox.Text.Split(',').ToList();
                Dictionary<string, List<string>> t = new Dictionary<string, List<string>>();

                foreach (string hl7Segment in hl7Segments)
                {
                    string segmentName = hl7Segment.Substring(0, 3).ToUpper();

                    if (!t.Keys.Contains(segmentName))
                    {
                        t.Add(segmentName, new List<string>() { hl7Segment.Substring(3, hl7Segment.Length - 3) });
                    }
                    else
                    {
                        t[segmentName].Add(hl7Segment.Substring(3, hl7Segment.Length - 3));
                    }
                }

                List<string> segments = t.Keys.ToList();

                List<string> pidSegments = hl7Util.GetMatchingHL7Segments(fileContents, segments);

                foreach (var pid in pidSegments)
                {
                    string[] segmentContent = pid.Split('|');
                    StringBuilder sb = new StringBuilder();
                    string delimiter = "";
                    foreach (var component in t[segmentContent[0]])
                    {
                        sb.Append(delimiter);
                        sb.Append(segmentContent[Int32.Parse(component)]);
                        delimiter = "|";
                    }
                    string content = $"{fileName}|{sb.ToString()}";

                    patientIds.Add(content);
                }
                File.WriteAllLines(Path.Combine(destinationPath, fileName), patientIds.ToArray());

                File.Move(Path.Combine(sourcePath, fileName), Path.Combine(processedDir, fileName));

                Console.WriteLine($"Processing {fileName} on thread {Thread.CurrentThread.ManagedThreadId}");
            });
        }

        private void GenerateReportUsingFolderPath()
        {
            string sourcePath = sourcePathTextBox.Text.TrimEnd();
            DirectoryInfo sourceDir = new DirectoryInfo(sourcePath);
            
            string destinationPath = $@"{sourcePath}\{sourceDir.Name}-Report";

            string processedDir = $@"{sourcePath}\{sourceDir.Name}-Processed";
            string targetFileName  = Path.Combine(sourcePath, $"{sourceDir.Name}-Report.txt");
            

            string[] fileNames = Directory.GetFiles(sourcePath, "*", SearchOption.AllDirectories);

            Directory.CreateDirectory(destinationPath);
            Directory.CreateDirectory(processedDir);


            Console.WriteLine("start-parallel-40");

            EmrDataSetLogic(sourcePath, destinationPath, processedDir, fileNames);
           
            Console.WriteLine("processing files completed");

            MergeAllFilesInDir(destinationPath, targetFileName);

            Console.WriteLine("**adding header row**");

            List<string> hl7Segments = reportContentTextBox.Text.Split(',').ToList();

            string headerRow = $@"FileName|{String.Join("|", hl7Segments)}";
            string currentContent = String.Empty;
            if (File.Exists(targetFileName))
            {
                currentContent = File.ReadAllText(targetFileName);
            }

            File.WriteAllText(targetFileName, headerRow + "\n" + currentContent);

            File.Copy(targetFileName, Path.ChangeExtension(targetFileName,".csv"));

            Console.WriteLine("**header row added**");
        }

        private static void MergeAllFilesInDir(string destinationPath, string targetFileName)
        {
            Console.WriteLine("**MergeAllFilesInDir started**");

            File.WriteAllLines(targetFileName, Directory.GetFiles(destinationPath, "*.txt").SelectMany(f => File.ReadLines(f).Where(x => x.Length > 0)));

            Console.WriteLine("**MergeAllFilesInDir completed**");
        }
    }
}
