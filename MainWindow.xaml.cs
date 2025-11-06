using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace ThreadingPractice
{
    public partial class MainWindow : Window
    {
        private List<Process> currentProcesses = new List<Process>();
        private readonly List<ProcessInfo> processList = new List<ProcessInfo>();

        private CancellationTokenSource loadingCts;
        private const string TestFileName = "test_data.txt";

        private CancellationTokenSource incrementCts;
        private int unsafeCounter = 0;
        private int safeCounter = 0;
        private readonly object lockObject = new object();

        private CancellationTokenSource semaphoreCts;
        private SemaphoreSlim semaphore;
        private ObservableCollection<ThreadStatus> threadStatuses = new ObservableCollection<ThreadStatus>();
        private List<Task> semaphoreTasks = new List<Task>();

        public MainWindow()
        {
            InitializeComponent();
            itemsThreadStatus.ItemsSource = threadStatuses;
        }


        private class ProcessInfo
        {
            public int Id { get; set; }
            public string ProcessName { get; set; }
            public string Status { get; set; }
        }

        private void BtnStartNotepad_Click(object sender, RoutedEventArgs e)
        {
            StartProcess("notepad.exe", "Блокнот");
        }

        private void BtnStartCalc_Click(object sender, RoutedEventArgs e)
        {
            StartCalculator();
        }

        private void StartProcess(string fileName, string friendlyName)
        {
            try
            {
                var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = fileName,
                        UseShellExecute = false
                    },
                    EnableRaisingEvents = true
                };

                process.Exited += (s, args) =>
                {
                    Dispatcher.Invoke(() =>
                    {
                        AddProcessLog($"{friendlyName} завершен (ID: {process.Id})");
                        UpdateProcessStatus(process.Id, "Завершен");
                        currentProcesses.RemoveAll(p => p.Id == process.Id);
                        UpdateKillButtonState();
                    });
                };

                if (process.Start())
                {
                    currentProcesses.Add(process);
                    var processInfo = new ProcessInfo
                    {
                        Id = process.Id,
                        ProcessName = friendlyName,
                        Status = "Запущен"
                    };
                    processList.Add(processInfo);

                    Dispatcher.Invoke(() =>
                    {
                        RefreshProcessList();
                        AddProcessLog($"{friendlyName} запущен (ID: {process.Id})");
                        UpdateKillButtonState();
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка запуска процесса: {ex.Message}");
            }
        }

        private void StartCalculator()
        {
            try
            {
                var process = Process.Start("calc.exe");

                if (process != null)
                {
                    Thread.Sleep(1000);

                    var calculatorProcesses = Process.GetProcessesByName("CalculatorApp");
                    if (calculatorProcesses.Length == 0)
                    {
                        calculatorProcesses = Process.GetProcessesByName("ApplicationFrameHost");
                    }

                    Process realProcess = null;
                    if (calculatorProcesses.Length > 0)
                    {
                        realProcess = calculatorProcesses[0];
                    }
                    else
                    {
                        realProcess = process;
                    }

                    var processInfo = new ProcessInfo
                    {
                        Id = realProcess.Id,
                        ProcessName = "Калькулятор",
                        Status = "Запущен"
                    };
                    processList.Add(processInfo);
                    currentProcesses.Add(realProcess);

                    realProcess.EnableRaisingEvents = true;
                    realProcess.Exited += (s, args) =>
                    {
                        Dispatcher.Invoke(() =>
                        {
                            AddProcessLog($"Калькулятор завершен (ID: {realProcess.Id})");
                            UpdateProcessStatus(realProcess.Id, "Завершен");
                            currentProcesses.RemoveAll(p => p.Id == realProcess.Id);
                            UpdateKillButtonState();
                        });
                    };

                    Dispatcher.Invoke(() =>
                    {
                        RefreshProcessList();
                        AddProcessLog($"Калькулятор запущен (ID: {realProcess.Id})");
                        UpdateKillButtonState();
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка запуска калькулятора: {ex.Message}");
            }
        }

        private void BtnKillProcess_Click(object sender, RoutedEventArgs e)
        {
            if (currentProcesses.Count > 0)
            {
                try
                {
                    foreach (var process in currentProcesses.ToList())
                    {
                        if (!process.HasExited)
                        {
                            process.Kill();
                            AddProcessLog($"Процесс принудительно завершен (ID: {process.Id})");
                            currentProcesses.Remove(process);
                        }
                    }
                    UpdateKillButtonState();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка завершения процесса: {ex.Message}");
                }
            }
        }

        private void UpdateProcessStatus(int processId, string status)
        {
            var process = processList.Find(p => p.Id == processId);
            if (process != null)
            {
                process.Status = status;
                RefreshProcessList();
            }
        }

        private void RefreshProcessList()
        {
            Dispatcher.Invoke(() =>
            {
                lstProcesses.ItemsSource = null;
                lstProcesses.ItemsSource = processList;
            });
        }

        private void UpdateKillButtonState()
        {
            Dispatcher.Invoke(() =>
            {
                btnKillProcess.IsEnabled = currentProcesses.Any(p => !p.HasExited);
            });
        }

        private void AddProcessLog(string message)
        {
            Dispatcher.Invoke(() =>
            {
                txtProcessLog.AppendText($"[{DateTime.Now:HH:mm:ss}] {message}\n");
                txtProcessLog.ScrollToEnd();
            });
        }



        private void BtnCreateTestFile_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var lines = new List<string>();
                for (int i = 1; i <= 100; i++)
                {
                    lines.Add($"Строка данных #{i}: {Guid.NewGuid()} - {DateTime.Now:yyyy-MM-dd HH:mm:ss.fff}");
                }
                File.WriteAllLines(TestFileName, lines);
                MessageBox.Show($"Тестовый файл создан: {TestFileName}\nСтрок: 100");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка создания файла: {ex.Message}");
            }
        }

        private async void BtnStartLoading_Click(object sender, RoutedEventArgs e)
        {
            if (!File.Exists(TestFileName))
            {
                MessageBox.Show("Сначала создайте тестовый файл!");
                return;
            }

            btnStartLoading.IsEnabled = false;
            btnStopLoading.IsEnabled = true;
            loadingCts = new CancellationTokenSource();

            try
            {
                await Task.Run(() => LoadDataInBackground(loadingCts.Token));
            }
            catch (OperationCanceledException)
            {
                UpdateLoadStatus("Загрузка отменена");
            }
            catch (Exception ex)
            {
                UpdateLoadStatus($"Ошибка: {ex.Message}");
            }
            finally
            {
                btnStartLoading.IsEnabled = true;
                btnStopLoading.IsEnabled = false;
            }
        }

        private void LoadDataInBackground(CancellationToken cancellationToken)
        {
            var lines = File.ReadAllLines(TestFileName);
            var result = new System.Text.StringBuilder();
            int totalLines = lines.Length;

            for (int i = 0; i < totalLines; i++)
            {
                if (cancellationToken.IsCancellationRequested)
                    return;

                Thread.Sleep(50);

                result.AppendLine(lines[i]);

                int progress = (i + 1) * 100 / totalLines;
                int currentLine = i + 1;

                Dispatcher.Invoke(() =>
                {
                    progressBar.Value = progress;
                    txtProgress.Text = $"{progress}%";
                    txtLoadStatus.Text = $"Загружено: {currentLine}/{totalLines} строк";

                    if (currentLine % 10 == 0)
                    {
                        txtLoadedData.Text = result.ToString();
                        txtLoadedData.ScrollToEnd();
                    }
                });
            }

            Dispatcher.Invoke(() =>
            {
                txtLoadedData.Text = result.ToString();
                UpdateLoadStatus("Загрузка завершена");
                progressBar.Value = 100;
                txtProgress.Text = "100%";
            });
        }

        private void BtnStopLoading_Click(object sender, RoutedEventArgs e)
        {
            loadingCts?.Cancel();
        }

        private void UpdateLoadStatus(string status)
        {
            Dispatcher.Invoke(() =>
            {
                txtLoadStatus.Text = status;
            });
        }


        private async void BtnStartIncrement_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(txtThreadCount.Text, out int threadCount) || threadCount < 1)
            {
                MessageBox.Show("Введите корректное количество потоков");
                return;
            }

            btnStartIncrement.IsEnabled = false;
            btnStopIncrement.IsEnabled = true;
            incrementCts = new CancellationTokenSource();

            unsafeCounter = 0;
            safeCounter = 0;

            UpdateCounterDisplay();
            AddThreadLog("Запуск инкремента...");

            var tasks = new List<Task>();

            for (int i = 0; i < threadCount; i++)
            {
                int threadId = i;
                tasks.Add(Task.Run(() => UnsafeIncrement(threadId, incrementCts.Token)));
            }

            for (int i = 0; i < threadCount; i++)
            {
                int threadId = i;
                tasks.Add(Task.Run(() => SafeIncrement(threadId, incrementCts.Token)));
            }

            try
            {
                await Task.WhenAll(tasks);
                AddThreadLog("Все потоки завершены");
            }
            catch (OperationCanceledException)
            {
                AddThreadLog("Инкремент отменен");
            }

            btnStartIncrement.IsEnabled = true;
            btnStopIncrement.IsEnabled = false;
        }

        private void UnsafeIncrement(int threadId, CancellationToken cancellationToken)
        {
            for (int i = 0; i < 1000; i++)
            {
                if (cancellationToken.IsCancellationRequested)
                    return;

                
                unsafeCounter++;

                Thread.Sleep(1); 

                if (i % 100 == 0)
                {
                    Dispatcher.Invoke(() =>
                    {
                        UpdateCounterDisplay();
                        AddThreadLog($"Поток {threadId} (unsafe): {i}/1000");
                    });
                }
            }

            Dispatcher.Invoke(() =>
            {
                AddThreadLog($"Поток {threadId} (unsafe) завершен");
            });
        }

        private void SafeIncrement(int threadId, CancellationToken cancellationToken)
        {
            for (int i = 0; i < 1000; i++)
            {
                if (cancellationToken.IsCancellationRequested)
                    return;


                lock (lockObject)
                {
                    safeCounter++;
                }

                Thread.Sleep(1); 

                if (i % 100 == 0)
                {
                    Dispatcher.Invoke(() =>
                    {
                        UpdateCounterDisplay();
                        AddThreadLog($"Поток {threadId} (safe): {i}/1000");
                    });
                }
            }

            Dispatcher.Invoke(() =>
            {
                AddThreadLog($"Поток {threadId} (safe) завершен");
            });
        }

        private void BtnStopIncrement_Click(object sender, RoutedEventArgs e)
        {
            incrementCts?.Cancel();
        }

        private void UpdateCounterDisplay()
        {
            Dispatcher.Invoke(() =>
            {
                txtUnsafeCounter.Text = unsafeCounter.ToString();
                txtSafeCounter.Text = safeCounter.ToString();

                if (unsafeCounter != safeCounter)
                {
                    txtUnsafeStatus.Text = $"Гонка данных! Ожидалось: {safeCounter}";
                }
                else
                {
                    txtUnsafeStatus.Text = "Корректно";
                }
                if (safeCounter > 0)
                {
                    txtSafeStatus.Text = "Коректно";
                }
            });
        }

        private void AddThreadLog(string message)
        {
            Dispatcher.Invoke(() =>
            {
                txtThreadLog.AppendText($"[{DateTime.Now:HH:mm:ss.fff}] {message}\n");
                txtThreadLog.ScrollToEnd();
            });
        }




        public class ThreadStatus : INotifyPropertyChanged
        {
            private string status;
            private string progress;
            private int progressValue;

            public int ThreadId { get; set; }

            public string Status
            {
                get => status;
                set { status = value; OnPropertyChanged(nameof(Status)); }
            }

            public string Progress
            {
                get => progress;
                set { progress = value; OnPropertyChanged(nameof(Progress)); }
            }

            public int ProgressValue
            {
                get => progressValue;
                set { progressValue = value; OnPropertyChanged(nameof(ProgressValue)); }
            }

            public event PropertyChangedEventHandler PropertyChanged;

            protected virtual void OnPropertyChanged(string propertyName)
            {
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
            }
        }

        private async void BtnStartSemaphore_Click(object sender, RoutedEventArgs e)
        {
            if (!int.TryParse(txtMaxParallelism.Text, out int maxParallelism) || maxParallelism < 1)
            {
                MessageBox.Show("Введите корректное значение максимального параллелизма");
                return;
            }

            if (!int.TryParse(txtTotalThreads.Text, out int totalThreads) || totalThreads < 1)
            {
                MessageBox.Show("Введите корректное количество потоков");
                return;
            }

            btnStartSemaphore.IsEnabled = false;
            btnStopSemaphore.IsEnabled = true;
            semaphoreCts = new CancellationTokenSource();

            semaphore = new SemaphoreSlim(maxParallelism);
            threadStatuses.Clear();
            semaphoreTasks.Clear();

            for (int i = 0; i < totalThreads; i++)
            {
                threadStatuses.Add(new ThreadStatus
                {
                    ThreadId = i,
                    Status = "Ожидание",
                    Progress = "0%",
                    ProgressValue = 0
                });
            }

            AddSemaphoreLog($"Запуск {totalThreads} потоков с ограничением {maxParallelism} параллельных");

            for (int i = 0; i < totalThreads; i++)
            {
                int threadId = i;
                var task = Task.Run(() => ProcessWithSemaphore(threadId, semaphoreCts.Token));
                semaphoreTasks.Add(task);
            }

            _ = Task.Run(async () =>
            {
                while (!semaphoreCts.Token.IsCancellationRequested && semaphoreTasks.Any(t => !t.IsCompleted))
                {
                    await Task.Delay(500);
                    UpdateSemaphoreStatus();
                }

                Dispatcher.Invoke(() =>
                {
                    UpdateSemaphoreStatus();
                    AddSemaphoreLog("Все потоки завершены");
                    btnStartSemaphore.IsEnabled = true;
                    btnStopSemaphore.IsEnabled = false;
                });
            });

            try
            {
                await Task.WhenAll(semaphoreTasks);
            }
            catch (OperationCanceledException)
            {
                AddSemaphoreLog("Обработка отменена");
            }
        }

        private async Task ProcessWithSemaphore(int threadId, CancellationToken cancellationToken)
        {
            try
            {
                UpdateThreadStatus(threadId, "Ожидание семафора", "0%", 0);

                await semaphore.WaitAsync(cancellationToken);

                UpdateThreadStatus(threadId, "Работает", "0%", 0);
                AddSemaphoreLog($"Поток {threadId} получил доступ к семафору");

                for (int progress = 0; progress <= 100; progress += 10)
                {
                    if (cancellationToken.IsCancellationRequested)
                        break;

                    await Task.Delay(300); 
                    UpdateThreadStatus(threadId, "Работает", $"{progress}%", progress);
                }

                if (!cancellationToken.IsCancellationRequested)
                {
                    UpdateThreadStatus(threadId, "Завершен", "100%", 100);
                    AddSemaphoreLog($"Поток {threadId} завершил работу");
                }
                else
                {
                    UpdateThreadStatus(threadId, "Отменен", "0%", 0);
                }
            }
            catch (OperationCanceledException)
            {
                UpdateThreadStatus(threadId, "Отменен", "0%", 0);
                AddSemaphoreLog($"Поток {threadId} отменен во время ожидания");
            }
            finally
            {
                try
                {
                    semaphore.Release();
                    AddSemaphoreLog($"Поток {threadId} освободил семафор");
                }
                catch (ObjectDisposedException)
                {
                    
                }
            }
        }

        private void BtnStopSemaphore_Click(object sender, RoutedEventArgs e)
        {
            semaphoreCts?.Cancel();
            semaphore?.Dispose();

            Dispatcher.Invoke(() =>
            {
                btnStartSemaphore.IsEnabled = true;
                btnStopSemaphore.IsEnabled = false;
            });
        }

        private void UpdateThreadStatus(int threadId, string status, string progress, int progressValue)
        {
            Dispatcher.Invoke(() =>
            {
                if (threadId < threadStatuses.Count)
                {
                    var threadStatus = threadStatuses[threadId];
                    threadStatus.Status = status;
                    threadStatus.Progress = progress;
                    threadStatus.ProgressValue = progressValue;
                }
            });
        }

        private void UpdateSemaphoreStatus()
        {
            Dispatcher.Invoke(() =>
            {
                int working = threadStatuses.Count(s => s.Status == "Работает");
                int completed = threadStatuses.Count(s => s.Status == "Завершен");
                int waiting = threadStatuses.Count(s => s.Status.Contains("Ожидание"));
                int canceled = threadStatuses.Count(s => s.Status == "Отменен");

                txtSemaphoreStatus.Text =
                    $"Работает: {working}, Завершено: {completed}, Ожидание: {waiting}, Отменено: {canceled}";
            });
        }

        private void AddSemaphoreLog(string message)
        {
            Dispatcher.Invoke(() =>
            {
                txtSemaphoreLog.AppendText($"[{DateTime.Now:HH:mm:ss.fff}] {message}\n");
                txtSemaphoreLog.ScrollToEnd();
            });
        }


        protected override void OnClosed(EventArgs e)
        {
            
            loadingCts?.Cancel();
            incrementCts?.Cancel();
            semaphoreCts?.Cancel();
            semaphore?.Dispose();

            foreach (var process in currentProcesses)
            {
                if (!process.HasExited)
                {
                    try { process.Kill(); } catch { }
                }
            }

            base.OnClosed(e);
        }
    }
}