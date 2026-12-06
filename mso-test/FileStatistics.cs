/*
 * Copyright the mso-test contributors.
 *
 * SPDX-License-Identifier: MPL-2.0
 */

using System;
using System.Collections.Generic;
using System.IO;

namespace mso_test
{
    internal class FileStatistics
    {

        private Dictionary<string, HashSet<string>> failOpenOriginalFiles = new Dictionary<string, HashSet<string>>();
        private Dictionary<string, HashSet<string>> passOpenOriginalFiles = new Dictionary<string, HashSet<string>>();
        private HashSet<string> hasNewFailOpenOriginalFiles = new HashSet<string>();
        private HashSet<string> hasNewPassOpenOriginalFiles = new HashSet<string>();
        public Dictionary<string, int> currFailOpenOriginalFilesNo = new Dictionary<string, int>();
        public Dictionary<string, int> currPassOpenOriginalFilesNo = new Dictionary<string, int>();
        const string failOpenOrigNameSuffix = "-failOpenOriginalFiles.txt";
        const string failOpenOrigNameTmpSuffix = "-failOpenOriginalFiles-tmp.txt";
        const string passOpenOrigNameSuffix = "-passOpenOriginalFiles.txt";
        const string passOpenOrigNameTmpSuffix = "-passOpenOriginalFiles-tmp.txt";
        const string failConvNameSuffix = "-failConvertFiles.txt";
        const string timeoutConvNameSuffix = "-timeoutConvertFiles.txt";
        const string failOpenConvNameSuffix = "-failOpenConvertedFiles.txt";
        const string timeoutOpenConvNameSuffix = "-timeoutOpenConvertedFiles.txt";
        const string passOpenConvNameSuffix = "-passOpenConvertedFiles.txt";

        // Temporary file streams that are filled when adding new items, and deleted in the end
        private Dictionary<string, StreamWriter> failOpenOriginalFilesTemp = new Dictionary<string, StreamWriter>();
        private Dictionary<string, StreamWriter> passOpenOriginalFilesTemp = new Dictionary<string, StreamWriter>();

        private Dictionary<string, long> timeToOpenOriginalFiles = new Dictionary<string, long>();

        // Conversion might be done by multiple parallel tasks, let's lock the methods that manipulate the collections
        private Dictionary<string, HashSet<string>> failConvertFiles = new Dictionary<string, HashSet<string>>();
        private Dictionary<string, HashSet<string>> timeoutConvertFiles = new Dictionary<string, HashSet<string>>();
        private Dictionary<string, long> timeToConvert = new Dictionary<string, long>();
        private object failLock = new object();
        private object timeoutLock = new object();
        private object timeLock = new object();

        private Dictionary<string, HashSet<string>> failOpenConvertedFiles = new Dictionary<string, HashSet<string>>();
        private Dictionary<string, HashSet<string>> timeoutOpenConvertedFiles = new Dictionary<string, HashSet<string>>();
        private Dictionary<string, long> timeToOpenConvertedFiles = new Dictionary<string, long>();
        private Dictionary<string, HashSet<string>> passOpenConvertedFiles = new Dictionary<string, HashSet<string>>();

        public void initOpenOriginalFileLists(DirectoryInfo baseDir, string typeName)
        {
            failOpenOriginalFiles[typeName] = ReadFileToSet(Path.Combine(baseDir.FullName, typeName + failOpenOrigNameSuffix));
            passOpenOriginalFiles[typeName] = ReadFileToSet(Path.Combine(baseDir.FullName, typeName + passOpenOrigNameSuffix));
            // Set up temporary files based on existing list of passing/failing files
            File.Delete(Path.Combine(baseDir.FullName, typeName + failOpenOrigNameTmpSuffix));
            File.Delete(Path.Combine(baseDir.FullName, typeName + passOpenOrigNameTmpSuffix));
            if (failOpenOriginalFiles[typeName].Count != 0)
                WriteSetToFile(baseDir, typeName + failOpenOrigNameTmpSuffix, failOpenOriginalFiles[typeName]);
            if (passOpenOriginalFiles[typeName].Count != 0)
                WriteSetToFile(baseDir, typeName + passOpenOrigNameTmpSuffix, passOpenOriginalFiles[typeName]);
            failOpenOriginalFilesTemp[typeName] = new StreamWriter(Path.Combine(baseDir.FullName, typeName + failOpenOrigNameTmpSuffix), true);
            passOpenOriginalFilesTemp[typeName] = new StreamWriter(Path.Combine(baseDir.FullName, typeName + passOpenOrigNameTmpSuffix), true);
        }

        public void saveOpenOriginalFileLists(DirectoryInfo baseDir, string typeName)
        {
            if (hasNewFailOpenOriginalFiles.Contains(typeName))
                WriteSetToFile(baseDir, typeName + failOpenOrigNameSuffix, failOpenOriginalFiles[typeName]);
            if (hasNewPassOpenOriginalFiles.Contains(typeName))
                WriteSetToFile(baseDir, typeName + passOpenOrigNameSuffix, passOpenOriginalFiles[typeName]);
            failOpenOriginalFilesTemp[typeName].Close();
            File.Delete(Path.Combine(baseDir.FullName, typeName + failOpenOrigNameTmpSuffix));
            passOpenOriginalFilesTemp[typeName].Close();
            File.Delete(Path.Combine(baseDir.FullName, typeName + passOpenOrigNameTmpSuffix));
        }

        public void saveFailedFileLists(DirectoryInfo baseDir, string typeName)
        {
            SaveFileList(baseDir, typeName, failConvNameSuffix, failConvertFiles);
            SaveFileList(baseDir, typeName, timeoutConvNameSuffix, timeoutConvertFiles);
            SaveFileList(baseDir, typeName, failOpenConvNameSuffix, failOpenConvertedFiles);
            SaveFileList(baseDir, typeName, timeoutOpenConvNameSuffix, timeoutOpenConvertedFiles);
            SaveFileList(baseDir, typeName, passOpenConvNameSuffix, passOpenConvertedFiles);
        }

        // Writes the list of files of the given type, or deletes the list left over from an earlier run
        // if there are none
        private static void SaveFileList(DirectoryInfo baseDir, string typeName, string nameSuffix, Dictionary<string, HashSet<string>> filesPerType)
        {
            string fileName = typeName + nameSuffix;
            string fullFileName = Path.Combine(baseDir.FullName, fileName);
            if (filesPerType.ContainsKey(typeName))
                WriteSetToFile(baseDir, fileName, filesPerType[typeName]);
            else if (File.Exists(fullFileName))
                File.Delete(fullFileName);
        }

        public int getCurrFailOpenOriginalFilesNo(string typeName)
        {
            if (!currFailOpenOriginalFilesNo.ContainsKey(typeName))
                return 0;
            return currFailOpenOriginalFilesNo[typeName];
        }

        public int getCurrPassOpenOriginalFilesNo(string typeName)
        {
            if (!currPassOpenOriginalFilesNo.ContainsKey(typeName))
                return 0;
            return currPassOpenOriginalFilesNo[typeName];
        }
        public void incrCurrFailOpenOriginalFilesNo(string typeName)
        {
            if (!currFailOpenOriginalFilesNo.ContainsKey(typeName))
                currFailOpenOriginalFilesNo.Add(typeName, 1);
            else
                currFailOpenOriginalFilesNo[typeName]++;
        }

        public void incrCurrPassOpenOriginalFilesNo(string typeName)
        {
            if (!currPassOpenOriginalFilesNo.ContainsKey(typeName))
                currPassOpenOriginalFilesNo.Add(typeName, 1);
            else
                currPassOpenOriginalFilesNo[typeName]++;
        }

        public void addToFailOpenOriginalFiles(string typeName, string fileName)
        {
            if (!failOpenOriginalFiles.ContainsKey(typeName))
                failOpenOriginalFiles.Add(typeName, new HashSet<string>());

            bool newItem = failOpenOriginalFiles[typeName].Add(fileName);
            if (newItem)
            {
                hasNewFailOpenOriginalFiles.Add(typeName);
                if (failOpenOriginalFilesTemp.ContainsKey(typeName))
                {
                    failOpenOriginalFilesTemp[typeName].WriteLine(fileName);
                    if (failOpenOriginalFiles[typeName].Count % 20 == 0)
                        failOpenOriginalFilesTemp[typeName].Flush();
                }
            }
        }
        public void addToPassOpenOriginalFiles(string typeName, string fileName)
        {
            if (!passOpenOriginalFiles.ContainsKey(typeName))
                passOpenOriginalFiles.Add(typeName, new HashSet<string>());

            bool newItem = passOpenOriginalFiles[typeName].Add(fileName);
            if (newItem)
            {
                hasNewPassOpenOriginalFiles.Add(typeName);
                if (passOpenOriginalFilesTemp.ContainsKey(typeName))
                {
                    passOpenOriginalFilesTemp[typeName].WriteLine(fileName);
                    if (passOpenOriginalFiles[typeName].Count % 1000 == 0)
                        passOpenOriginalFilesTemp[typeName].Flush();
                }
            }
        }

        public void addToFailConvertFiles(string typeName, string fileName)
        {
            lock (failLock)
                AddToFileSet(failConvertFiles, typeName, fileName);
        }

        public void addToTimeoutConvertFiles(string typeName, string fileName)
        {
            lock (timeoutLock)
                AddToFileSet(timeoutConvertFiles, typeName, fileName);
        }

        public void addToFailOpenConvertedFiles(string typeName, string fileName)
        {
            AddToFileSet(failOpenConvertedFiles, typeName, fileName);
        }

        public void addToTimeoutOpenConvertedFiles(string typeName, string fileName)
        {
            AddToFileSet(timeoutOpenConvertedFiles, typeName, fileName);
        }

        public void addToPassOpenConvertedFiles(string typeName, string fileName)
        {
            AddToFileSet(passOpenConvertedFiles, typeName, fileName);
        }

        private static void AddToFileSet(Dictionary<string, HashSet<string>> filesPerType, string typeName, string fileName)
        {
            if (!filesPerType.TryGetValue(typeName, out var fileSet))
            {
                fileSet = new HashSet<string>();
                filesPerType.Add(typeName, fileSet);
            }
            fileSet.Add(fileName);
        }

        public bool isFailOpenOriginalFile(string typeName, string fileName)
        {
            return failOpenOriginalFiles.TryGetValue(typeName, out var fileSet) && fileSet.Contains(fileName);
        }

        public bool isPassOpenOriginalFile(string typeName, string fileName)
        {
            return passOpenOriginalFiles.TryGetValue(typeName, out var fileSet) && fileSet.Contains(fileName);
        }
        public int getPassOpenOriginalFilesNo(string typeName)
        {
            return passOpenOriginalFiles.TryGetValue(typeName, out var fileSet) ? fileSet.Count : 0;
        }
        public int getFailConvertFilesNo(string typeName)
        {
            return failConvertFiles.TryGetValue(typeName, out var fileSet) ? fileSet.Count : 0;
        }
        public int getTimeoutConvertFilesNo(string typeName)
        {
            return timeoutConvertFiles.TryGetValue(typeName, out var fileSet) ? fileSet.Count : 0;
        }
        public int getFailOpenConvertedFilesNo(string typeName)
        {
            return failOpenConvertedFiles.TryGetValue(typeName, out var fileSet) ? fileSet.Count : 0;
        }
        public int getTimeoutOpenConvertedFilesNo(string typeName)
        {
            return timeoutOpenConvertedFiles.TryGetValue(typeName, out var fileSet) ? fileSet.Count : 0;
        }

        public void addTimeToOpenOriginalFiles(string typeName, long timeSpanInMs)
        {
            if (!timeToOpenOriginalFiles.ContainsKey(typeName))
                timeToOpenOriginalFiles[typeName] = timeSpanInMs;
            else
                timeToOpenOriginalFiles[typeName] += timeSpanInMs;
        }

        public void addTimeToConvert(string typeName, long timeSpanInMs)
        {
            lock(timeLock)
                if (!timeToConvert.ContainsKey(typeName))
                    timeToConvert[typeName] = timeSpanInMs;
                else
                    timeToConvert[typeName] += timeSpanInMs;
        }

        public void addTimeToOpenConvertedFiles(string typeName, long timeSpanInMs)
        {
            if (!timeToOpenConvertedFiles.ContainsKey(typeName))
                timeToOpenConvertedFiles[typeName] = timeSpanInMs;
            else
                timeToOpenConvertedFiles[typeName] += timeSpanInMs;
        }

        public long getTimeToOpenOriginalFiles(string typeName)
        {
            return timeToOpenOriginalFiles.TryGetValue(typeName, out var time) ? time : 0;
        }

        public long getTimeToConvert(string typeName)
        {
            return timeToConvert.TryGetValue(typeName, out var time) ? time : 0;
        }

        public long getTimeToOpenConvertedFiles(string typeName)
        {
            return timeToOpenConvertedFiles.TryGetValue(typeName, out var time) ? time : 0;
        }
        public static HashSet<string> ReadFileToSet(string fileName)
        {
            HashSet<string> set = new HashSet<string>();
            try
            {
                using (StreamReader reader = new StreamReader(fileName))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        set.Add(line.Trim());
                    }
                }
            }
            catch (FileNotFoundException)
            {
            }
            return set;
        }

        public static void WriteSetToFile(DirectoryInfo baseDir, string fileName, HashSet<string> hashed)
        {
            try
            {
                SortedSet<string> sorted = new SortedSet<string>(hashed);
                using (StreamWriter writer = new StreamWriter(Path.Combine(baseDir.FullName, fileName)))
                {
                    foreach (string entry in sorted)
                    {
                        writer.WriteLine(entry);
                    }
                }
            }
            catch (Exception)
            {
            }
        }
    }
}
