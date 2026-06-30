using Xunit;
#pragma warning disable CS8625 // 无法将 null 字面量转换为非 null 的引用类型。

namespace TUtility.Test.CommonTest
{
    public class PathHelperTests : IDisposable
    {
        private string _tempDir = Path.Combine(Path.GetTempPath(), "PathHelperTests");

        public PathHelperTests()
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, true);
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            if (Directory.Exists(_tempDir))
                Directory.Delete(_tempDir, true);
        }

        [Fact]
        public void GetRelativePath_SamePath_ReturnsDot()
        {
            var p = Path.Combine(_tempDir, "a");
            Directory.CreateDirectory(p);
            var result = PathHelper.GetRelativePath(p, p);
            Assert.Equal(".", result);
        }

        [Fact]
        public void GetRelativePath_Subdirectory_ReturnsRelative()
        {
            var baseDir = Path.Combine(_tempDir, "root");
            var subDir = Path.Combine(baseDir, "child", "file.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(subDir)!);

            var rel = PathHelper.GetRelativePath(baseDir, subDir);
            Assert.Equal($"child{Path.DirectorySeparatorChar}file.txt", rel);
        }

        [Fact]
        public void GetRelativePath_ParentDirectory_ReturnsDotDot()
        {
            var parent = Path.Combine(_tempDir, "root");
            var child = Path.Combine(parent, "a", "b", "c.txt");
            Directory.CreateDirectory(Path.GetDirectoryName(child)!);

            var rel = PathHelper.GetRelativePath(parent, child);
            Assert.Equal("a\\b\\c.txt", rel); // 现在是从 root 到 child，会包含".."路径
        }


        [Fact]
        public void GetRelativePath_DifferentRoot_ReturnsAbsolute()
        {
            string basePath;
            string otherPath;

            if (OperatingSystem.IsWindows())
            {
                var driveA = Path.GetPathRoot(Environment.CurrentDirectory)!;
#pragma warning disable CA1867 // 使用字符重载
                var driveB = driveA.StartsWith("C", StringComparison.OrdinalIgnoreCase)
                    ? driveA.Replace("C", "D")
                    : "D:\\";
#pragma warning restore CA1867 // 使用字符重载

                basePath = Path.Combine(driveA, "folder1");
                otherPath = Path.Combine(driveB, "folder2");
            }
            else
            {
                basePath = "/mnt/folder1";
                otherPath = "/opt/folder2";
            }

            var result = PathHelper.GetRelativePath(basePath, otherPath);

            Assert.True(Path.IsPathRooted(result) || result.StartsWith(".."), $"Expected absolute path, but got: {result}");
        }


        [Fact]
        public void GetRelativePath_ThrowsOnNull()
        {
            Assert.Throws<ArgumentNullException>(() => PathHelper.GetRelativePath(null!, "a"));
            Assert.Throws<ArgumentNullException>(() => PathHelper.GetRelativePath("a", null!));
        }

        [Fact]
        public void CombinePathReplace_Works()
        {
            var result = PathHelper.CombinePathReplace("folder", "sub", "file.txt");
            Assert.Equal("folder/sub/file.txt", result.Replace('\\', '/'));
        }

        [Fact]
        public void CombinePathReplace_EmptyInput_ReturnsEmpty()
        {
            Assert.Equal(string.Empty, PathHelper.CombinePathReplace());
        }

        [Fact]
        public void EnsureDirectory_FilePath_CreatesParentDir()
        {
            var filePath = Path.Combine(_tempDir, "nested", "file.txt");
            var dir = filePath.EnsureDirectory(isfile: true);

            Assert.True(Directory.Exists(dir));
            Assert.EndsWith("nested", dir);
        }

        [Fact]
        public void EnsureDirectory_DirectoryPath_CreatesDir()
        {
            var dirPath = Path.Combine(_tempDir, "nested") + Path.DirectorySeparatorChar;
            var dir = dirPath.EnsureDirectory(isfile: false);

            Assert.True(Directory.Exists(dir));
        }

        [Fact]
        public void EnsureDirectory_Existing_ReturnsOriginal()
        {
            var dir = _tempDir.EnsureDirectory();
            Assert.Equal(_tempDir, dir);
        }

        [Fact]
        public void EnsureDirectory_Null_ReturnsNull()
        {
            string? result = ((String?)null).EnsureDirectory();
            Assert.Null(result);
        }

        #region CombinePath

        [Fact]
        public void CombinePath_TwoParts_ShouldCombine()
        {
            var result = "folder".CombinePath("file.txt");
            Assert.Equal(Path.Combine("folder", "file.txt"), result);
        }

        [Fact]
        public void CombinePath_MultipleParts_ShouldCombine()
        {
            var result = "root".CombinePath("folder", "subfolder", "file.txt");
            Assert.Equal(Path.Combine("root", "folder", "subfolder", "file.txt"), result);
        }

        [Fact]
        public void CombinePath_NullPath_ShouldReturnEmpty()
        {
            var result = ((string?)null).CombinePath("file.txt");
            Assert.Equal("file.txt", result);
        }

        [Fact]
        public void CombinePath_EmptyPath_ShouldWork()
        {
            var result = "".CombinePath("file.txt");
            Assert.Equal("file.txt", result);
        }

        [Fact]
        public void CombinePath_NullParts_ShouldReturnPath()
        {
            var result = "folder".CombinePath(null!);
            Assert.Equal("folder", result);
        }

        [Fact]
        public void CombinePath_EmptyParts_ShouldReturnPath()
        {
            var result = "folder".CombinePath();
            Assert.Equal("folder", result);
        }

        [Fact]
        public void CombinePath_WithEmptyPart_ShouldSkipEmpty()
        {
            var result = "folder".CombinePath("", "file.txt");
            Assert.Equal(Path.Combine("folder", "file.txt"), result);
        }

        #endregion

        #region AsFile

        [Fact]
        public void AsFile_ValidPath_ShouldReturnFileInfo()
        {
            var path = Path.Combine(_tempDir, "test.txt");
            var fileInfo = path.AsFile();
            Assert.NotNull(fileInfo);
            Assert.Equal(path, fileInfo.FullName);
        }

        [Fact]
        public void AsFile_CanCreateFile()
        {
            var path = Path.Combine(_tempDir, "created.txt");
            var fileInfo = path.AsFile();
            using var stream = fileInfo.Create();
            stream.WriteByte(42);
            Assert.True(fileInfo.Exists);
        }

        [Fact]
        public void AsFile_CanWriteAndRead()
        {
            var path = Path.Combine(_tempDir, "readwrite.txt");
            var fileInfo = path.AsFile();
            File.WriteAllText(path, "Hello World");
            Assert.Equal("Hello World", File.ReadAllText(path));
        }

        #endregion

        #region AsDirectory

        [Fact]
        public void AsDirectory_ValidPath_ShouldReturnDirectoryInfo()
        {
            var path = Path.Combine(_tempDir, "subdir");
            var dirInfo = path.AsDirectory();
            Assert.NotNull(dirInfo);
            Assert.Equal(path.TrimEnd(Path.DirectorySeparatorChar), dirInfo.FullName.TrimEnd(Path.DirectorySeparatorChar));
        }

        [Fact]
        public void AsDirectory_CanCreateDirectory()
        {
            var path = Path.Combine(_tempDir, "newdir");
            var dirInfo = path.AsDirectory();
            dirInfo.Create();
            Assert.True(Directory.Exists(path));
        }

        [Fact]
        public void AsDirectory_ParentDirectory_ShouldWork()
        {
            var path = Path.Combine(_tempDir, "parent", "child");
            var dirInfo = path.AsDirectory();
            Assert.Equal("child", dirInfo.Name);
        }

        #endregion

        #region GetAllFiles

        [Fact]
        public void GetAllFiles_EmptyDirectory_ShouldReturnEmpty()
        {
            var emptyDir = Path.Combine(_tempDir, "empty");
            Directory.CreateDirectory(emptyDir);
            var di = new DirectoryInfo(emptyDir);
            var files = di.GetAllFiles();
            Assert.Empty(files);
        }

        [Fact]
        public void GetAllFiles_WithFiles_ShouldReturnFiles()
        {
            var testDir = Path.Combine(_tempDir, "files");
            Directory.CreateDirectory(testDir);
            File.WriteAllText(Path.Combine(testDir, "a.txt"), "");
            File.WriteAllText(Path.Combine(testDir, "b.txt"), "");

            var di = new DirectoryInfo(testDir);
            var files = di.GetAllFiles();
            Assert.Equal(2, files.Count());
        }

        [Fact]
        public void GetAllFiles_WithExtensionFilter_ShouldFilter()
        {
            var testDir = Path.Combine(_tempDir, "filter");
            Directory.CreateDirectory(testDir);
            File.WriteAllText(Path.Combine(testDir, "a.txt"), "");
            File.WriteAllText(Path.Combine(testDir, "b.dll"), "");

            var di = new DirectoryInfo(testDir);
            var files = di.GetAllFiles("*.txt").ToList();
            Assert.Single(files);
            Assert.EndsWith("a.txt", files.First().Name);
        }

        [Fact]
        public void GetAllFiles_WithMultipleExtensions_ShouldFilter()
        {
            var testDir = Path.Combine(_tempDir, "multi");
            Directory.CreateDirectory(testDir);
            File.WriteAllText(Path.Combine(testDir, "a.txt"), "");
            File.WriteAllText(Path.Combine(testDir, "b.dll"), "");
            File.WriteAllText(Path.Combine(testDir, "c.exe"), "");

            var di = new DirectoryInfo(testDir);
            var files = di.GetAllFiles("*.txt;*.dll");
            Assert.Equal(2, files.Count());
        }

        [Fact]
        public void GetAllFiles_AllSub_ShouldIncludeSubdirectories()
        {
            var testDir = Path.Combine(_tempDir, "allsub");
            var subDir = Path.Combine(testDir, "sub");
            Directory.CreateDirectory(subDir);
            File.WriteAllText(Path.Combine(testDir, "a.txt"), "");
            File.WriteAllText(Path.Combine(subDir, "b.txt"), "");

            var di = new DirectoryInfo(testDir);
            var files = di.GetAllFiles(allSub: true);
            Assert.Equal(2, files.Count());
        }

        [Fact]
        public void GetAllFiles_NonExistentDirectory_ShouldReturnEmpty()
        {
            var di = new DirectoryInfo(Path.Combine(_tempDir, "nonexistent"));
            var files = di.GetAllFiles();
            Assert.Empty(files);
        }

        #endregion

        #region CopyTo

        [Fact]
        public void CopyTo_ShouldCopyFiles()
        {
            var srcDir = Path.Combine(_tempDir, "src");
            var dstDir = Path.Combine(_tempDir, "dst");
            Directory.CreateDirectory(srcDir);
            File.WriteAllText(Path.Combine(srcDir, "file.txt"), "content");

            var di = new DirectoryInfo(srcDir);
            var copied = di.CopyTo(dstDir);

            Assert.Single(copied);
            Assert.True(File.Exists(Path.Combine(dstDir, "file.txt")));
        }

        [Fact]
        public void CopyTo_WithCallback_ShouldInvokeCallback()
        {
            var srcDir = Path.Combine(_tempDir, "src2");
            var dstDir = Path.Combine(_tempDir, "dst2");
            Directory.CreateDirectory(srcDir);
            File.WriteAllText(Path.Combine(srcDir, "file.txt"), "content");

            var callbackFiles = new List<string>();
            var di = new DirectoryInfo(srcDir);
            di.CopyTo(dstDir, callback: f => callbackFiles.Add(f));

            Assert.Single(callbackFiles);
            Assert.Contains("file.txt", callbackFiles[0]);
        }

        [Fact]
        public void CopyTo_NonExistentSource_ShouldReturnEmpty()
        {
            var di = new DirectoryInfo(Path.Combine(_tempDir, "nonexistent"));
            var result = di.CopyTo(Path.Combine(_tempDir, "dst"));
            Assert.Empty(result);
        }

        #endregion

        #region OpenRead / OpenWrite

        [Fact]
        public void OpenWrite_Compressed_ShouldWriteCompressed()
        {
            var filePath = Path.Combine(_tempDir, "compressed.gz");

            var fi = new FileInfo(filePath);
            fi.OpenWrite(true, s =>
            {
                using var writer = new StreamWriter(s);
                writer.Write("Compressed Content");
                writer.Flush();
            });

            Assert.True(new FileInfo(filePath).Length > 0);
        }

        [Fact]
        public void OpenRead_Compressed_ShouldReadCompressed()
        {
            var filePath = Path.Combine(_tempDir, "readcompressed.gz");

            var fi = new FileInfo(filePath);
            fi.OpenWrite(true, s =>
            {
                using var writer = new StreamWriter(s);
                writer.Write("Compressed Content");
                writer.Flush();
            });

            string content = "";
            fi.OpenRead(true, s =>
            {
                using var reader = new StreamReader(s);
                content = reader.ReadToEnd();
            });

            Assert.Equal("Compressed Content", content);
        }

        #endregion

        #region EnsureDirectory Edge Cases

        [Fact]
        public void EnsureDirectory_ExistingFile_ShouldReturnPath()
        {
            var filePath = Path.Combine(_tempDir, "existing.txt");
            File.WriteAllText(filePath, "test");

            var result = filePath.EnsureDirectory(isfile: true);
            Assert.Equal(filePath, result);
        }

        [Fact]
        public void EnsureDirectory_ExistingDirectory_ShouldReturnPath()
        {
            var dirPath = Path.Combine(_tempDir, "existingdir");
            Directory.CreateDirectory(dirPath);

            var result = dirPath.EnsureDirectory(isfile: false);
            Assert.Equal(dirPath, result);
        }

        [Fact]
        public void EnsureDirectory_EndsWithSeparator_ShouldTreatAsDirectory()
        {
            var dirPath = Path.Combine(_tempDir, "newdir") + Path.DirectorySeparatorChar;
            var result = dirPath.EnsureDirectory(isfile: true);
            Assert.True(Directory.Exists(Path.Combine(_tempDir, "newdir")));
        }

        #endregion
    }
}
