namespace AJut.UX
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.IO.Pipes;
    using System.Linq;
    using System.Net.Sockets;
    using System.Runtime.InteropServices;
    using System.Runtime.Versioning;
    using System.Security.Cryptography;
    using System.Security.Principal;
    using System.Text;
    using System.Threading;
    using System.Threading.Tasks;
    using Microsoft.Win32.SafeHandles;

    /// <summary>
    /// What is behind <c>AJutSingleInstanceApp</c> on WPF, WinUI3, AppKit, and GTK: it decides which copy of an app is the first,
    /// and carries a second copy's launch to it over a named pipe. Apps use <c>AJutSingleInstanceApp</c>, which puts the launches
    /// on the UI thread.
    /// </summary>
    public sealed class AJutSingleInstanceAppCore : IDisposable
    {
        private const string kLogTag = "[SINGLE-INSTANCE]";

        // What the running copy sends back: its UI thread has the launch, it's ready for the launch's attachment, or its
        //  event handlers are done with that attachment
        private const byte kTakenReply = 1;
        private const byte kSendAttachmentReply = 2;
        private const byte kAttachmentHandledReply = 3;

        // What the second copy sends back once it has sent the attachment, or couldn't
        private const byte kAttachmentDone = 1;

        private readonly AJutSingleInstanceAppConfig m_config;
        private readonly IReadOnlyList<string> m_arguments;
        private readonly string m_workingFolder;
        private readonly CancellationTokenSource m_closing = new CancellationTokenSource();
        private readonly TaskCompletionSource<Action<Action>> m_runOnUIThread = new TaskCompletionSource<Action<Action>>(TaskCreationOptions.RunContinuationsAsynchronously);
        private NamedPipeServerStream? m_pipe;
        private UnixInstanceLock? m_unixLock;
        private bool m_isClaimed;

        // ===========[ Setup/Construction/Teardown ]===================================

        public AJutSingleInstanceAppCore (AJutSingleInstanceAppConfig config)
            : this(config, Environment.GetCommandLineArgs().Skip(1).ToArray(), DetermineWorkingFolder(Environment.CurrentDirectory, AppContext.BaseDirectory, Environment.GetEnvironmentVariable("PWD")))
        {
        }

        internal AJutSingleInstanceAppCore (AJutSingleInstanceAppConfig config, IReadOnlyList<string> arguments, string workingFolder)
        {
            m_config = config;
            m_arguments = arguments;
            m_workingFolder = workingFolder;
            this.PipeName = BuildPipeName(config.AppKey);
        }

        /// <summary>Stops listening, which lets the next launch be the first copy. An app that is ending has no need to call it.</summary>
        public void Dispose ()
        {
            m_closing.Cancel();
            m_pipe?.Dispose();
            m_pipe = null;
            m_isClaimed = false;

            // Last, so the next copy's pipe isn't made until this one's file is gone
            m_unixLock?.Dispose();
            m_unixLock = null;
        }

        // ===========[ Events ]===================================

        /// <summary>A second copy was started. Raised wherever <see cref="StartDelivering"/> was told to.</summary>
        public event EventHandler<AnotherLaunchEventArgs>? AnotherLaunchArrived;

        // ===========[ Properties ]===================================

        /// <summary>
        /// For a stack whose launches can come with something the pipe can't carry, such as a live COM object, and which has
        /// its own way to get it across. Called in a second copy, this finds what there is to send and returns what sends it
        /// to the running copy's process, or null when this launch has nothing of the kind.
        /// </summary>
        public Func<Func<int, Task>?>? FindAttachment { get; init; }

        /// <summary>
        /// The running copy's side of <see cref="FindAttachment"/>. Given a launch that has an attachment, it gets ready for
        /// it, calls what it's given to have it sent, and returns the launch with what arrived. The launch is raised either way.
        /// </summary>
        public Func<AnotherLaunchEventArgs, Func<Task>, Task<AnotherLaunchEventArgs>>? ReceiveAttachment { get; init; }

        /// <summary>
        /// For a desktop that only lets a running app come to the front with a token it gave the copy that was just started.
        /// Called in a second copy, this returns that token, or null when there is none.
        /// </summary>
        public Func<string?>? FindStartupToken { get; init; }

        /// <summary>
        /// The running copy's side of <see cref="FindStartupToken"/>. Given the token on the UI thread, right before the event is
        /// raised, so that a window the event's handlers bring forward can use it.
        /// </summary>
        public Action<string>? UseStartupToken { get; init; }

        internal string PipeName { get; init; }

        /// <summary>
        /// How long the first copy gives another to send its launch, and to leave once it's answered. Neither has anything to
        /// wait on, so one that takes this long is stuck, and would keep every later launch waiting.
        /// </summary>
        internal TimeSpan StuckClientLimit { get; init; } = TimeSpan.FromSeconds(5);

        // ===========[ Public Interface Methods ]===================================

        /// <summary>
        /// Makes this the first copy, or hands its launch to the copy that already is. Blocks for up to
        /// <see cref="AJutSingleInstanceAppConfig.AnswerTimeout"/>, and for as long as the config's callback takes.
        /// </summary>
        /// <returns>True when this copy should start up, false when it should end</returns>
        public bool TryClaim ()
        {
            // ------ Why the pipe alone decides who is first on Windows
            //
            // Windows lets a pipe's name be created once (FILE_FLAG_FIRST_PIPE_INSTANCE, which .NET sets when the most
            //  instances allowed is one), so of any number of copies started together exactly one gets it and the rest are
            //  refused. The same instance then serves every launch in turn and is never closed in between, so the name stays
            //  taken for as long as the process lives, and Windows gives it up however the process ends.
            //  https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-createnamedpipea
            //
            // The usual mutex would be a second thing to keep in step: there would be a moment where the mutex is held and
            //  the pipe isn't there yet, and a mutex belongs to a thread, so it would be let go if that thread ended.
            //
            // On the Mac and Linux a pipe's name can be taken from the copy that has it, so a lock decides: see UnixInstanceLock.
            if (m_isClaimed)
            {
                return true;
            }

            while (true)
            {
                // On the thread pool, so nothing here waits on the thread that is blocked waiting for it
                Attempt attempt = Task.Run(this.ClaimOrHandOverAsync).GetAwaiter().GetResult();
                switch (attempt.Outcome)
                {
                    case eOutcome.Claimed:
                        m_isClaimed = true;
                        return true;

                    case eOutcome.HandedOver:
                        Logger.LogInfo($"{kLogTag} '{m_config.AppKey}' is already running, and has this launch now");
                        return false;
                }

                // Nobody answered, so it's the app's call
                string description = $"{kLogTag} '{m_config.AppKey}' is already running but did not take this launch within {m_config.AnswerTimeout.TotalSeconds} seconds ({attempt.Unanswered.Reason})";
                if (m_config.OnRunningAppNotAnswering == null)
                {
                    Logger.LogError($"{description}. Ending this copy, since {nameof(AJutSingleInstanceAppConfig)}.{nameof(AJutSingleInstanceAppConfig.OnRunningAppNotAnswering)} isn't set");
                    return false;
                }

                eUnansweredLaunchResponse response = m_config.OnRunningAppNotAnswering(attempt.Unanswered);
                Logger.LogInfo($"{description}. The app chose {response}");
                switch (response)
                {
                    case eUnansweredLaunchResponse.TryAgain:
                        continue;

                    case eUnansweredLaunchResponse.RunAnyway:
                        return true;

                    default:
                        return false;
                }
            }
        }

        /// <summary>
        /// Starts raising <see cref="AnotherLaunchArrived"/>, including for launches already waiting. Until then they are held,
        /// each for as long as its own copy waits. Only the first call counts.
        /// </summary>
        /// <param name="runOnUIThread">Queues an action on the UI thread. What it's given counts as answered once it runs.</param>
        public void StartDelivering (Action<Action> runOnUIThread)
        {
            m_runOnUIThread.TrySetResult(runOnUIThread);
        }

        // ===========[ Helper Methods ]===================================

        /// <summary>
        /// The folder this copy was started in. .NET for macOS moves an app to its own .app folder before Main runs, so there it is
        /// the one that whoever started the app says they were in (PWD), which a terminal keeps up to date.
        /// </summary>
        internal static string DetermineWorkingFolder (string currentFolder, string programFolder, string? startersFolder)
        {
            const string kMacAppExtension = ".app";
            string current = currentFolder.TrimEnd('/');
            bool wasMoved = current.EndsWith(kMacAppExtension, StringComparison.OrdinalIgnoreCase)
                && programFolder.StartsWith(current + "/", StringComparison.Ordinal);

            return wasMoved && Path.IsPathRooted(startersFolder) && Directory.Exists(startersFolder) ? startersFolder : currentFolder;
        }

        private static string BuildPipeName (string appKey)
        {
            if (!OperatingSystem.IsWindows())
            {
                return UnixInstanceLock.BuildPipePath(appKey);
            }

            // Pipe names are shared by the whole machine, so the user and the session are in the name to keep people apart.
            //  Hashed because a key can hold characters a pipe name can't, and a name has a length limit.
            using WindowsIdentity user = WindowsIdentity.GetCurrent();
            using Process thisProcess = Process.GetCurrentProcess();
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{user.User?.Value}|{thisProcess.SessionId}|{appKey}"));
            return $"AJut.SingleInstanceApp.{Convert.ToHexString(hash)}";
        }

        // ------ The second copy's side

        private async Task<Attempt> ClaimOrHandOverAsync ()
        {
            // Retries come this far apart, and a connect gives up this soon, so a first copy that finishes closing is
            //  noticed about as quickly as a person would notice
            TimeSpan kRetryPause = TimeSpan.FromMilliseconds(20);

            byte[]? message = null;
            Func<int, Task>? sendAttachment = null;
            var unanswered = new UnansweredLaunch(eUnansweredLaunchReason.TimedOut, null);
            using var timeUp = new CancellationTokenSource(m_config.AnswerTimeout);
            try
            {
                while (true)
                {
                    // 1. Be the first, if nobody is
                    switch (this.TryStartListening())
                    {
                        case eListenResult.Listening:
                        case eListenResult.NotPossible:
                            return new Attempt(eOutcome.Claimed);

                        case eListenResult.AccessDenied:
                            unanswered = unanswered with { Reason = eUnansweredLaunchReason.AccessDenied };
                            break;
                    }

                    if (message == null)
                    {
                        sendAttachment = this.FindAttachment?.Invoke();
                        message = LaunchMessage.Write(m_arguments, m_workingFolder, hasAttachment: sendAttachment != null, this.FindStartupToken?.Invoke());
                    }

                    // 2. Somebody does, so give them the launch. This copy's end of the pipe has to be closed before the next
                    //     time around, since the name isn't free again while either end is open.
                    using (var pipe = new NamedPipeClientStream(
                        ".",
                        this.PipeName,
                        PipeDirection.InOut,
                        PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly,
                        TokenImpersonationLevel.Anonymous
                    ))
                    {
                        if (await TryConnectAsync(pipe, timeUp.Token).ConfigureAwait(false) is eUnansweredLaunchReason refusal)
                        {
                            unanswered = unanswered with { Reason = refusal };
                        }

                        if (pipe.IsConnected)
                        {
                            int? runningProcessId = FindServerProcessId(pipe.SafePipeHandle);
                            unanswered = new UnansweredLaunch(eUnansweredLaunchReason.TimedOut, runningProcessId);
                            if (await this.TryHandOverAsync(pipe, message, sendAttachment, runningProcessId, timeUp.Token).ConfigureAwait(false))
                            {
                                return new Attempt(eOutcome.HandedOver);
                            }
                        }
                    }

                    // 3. They went away partway, or can't be reached. They may be closing, which frees the name, so go around
                    //     again. That holds for a refusal too: an app that restarts itself as administrator is one.
                    await Task.Delay(kRetryPause, timeUp.Token).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException)
            {
                return new Attempt(eOutcome.Unanswered, unanswered);
            }
        }

        /// <summary>Connects if the running copy is free to. Returns why not when it refused, and null otherwise.</summary>
        private static async Task<eUnansweredLaunchReason?> TryConnectAsync (NamedPipeClientStream pipe, CancellationToken timeUp)
        {
            TimeSpan kConnectLimit = TimeSpan.FromMilliseconds(100);
            try
            {
                await pipe.ConnectAsync(kConnectLimit, timeUp).ConfigureAwait(false);
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                // ------ One copy run as administrator, and one not
                //
                // CurrentUserOnly has both ends check who owns the pipe, and what Windows makes the owner is different for
                //  an administrator's elevated process (the Administrators group) and their ordinary ones (the user). So the
                //  two never connect, whichever is first. That is left as it is: an elevated app that takes instructions
                //  from any ordinary process would let one do things it was never given the rights to.
                //  https://github.com/dotnet/runtime/blob/main/src/libraries/System.IO.Pipes/src/System/IO/Pipes/NamedPipeClientStream.Windows.cs (ValidateRemotePipeUser)
                //
                // On Linux it is the same check, on who runs each copy, and it is sudo that makes two different users. On the Mac each
                //  user has a folder of their own for this, root included, so the two never meet.
                return eUnansweredLaunchReason.AccessDenied;
            }
            catch (SocketException exc) when (exc.SocketErrorCode == SocketError.AccessDenied)
            {
                return eUnansweredLaunchReason.AccessDenied;
            }
            catch (Exception exc) when (exc is TimeoutException or IOException or SocketException)
            {
                // Serving another launch, or gone
                return null;
            }
        }

        private async Task<bool> TryHandOverAsync (NamedPipeClientStream pipe, byte[] message, Func<int, Task>? sendAttachment, int? runningProcessId, CancellationToken timeUp)
        {
            // Windows only lets a process take the foreground if it has the right to, and it's this copy the user just
            //  started. Passed on before the launch is sent, so the running copy has it by the time its event is raised.
            //  https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-allowsetforegroundwindow
            if (OperatingSystem.IsWindows() && (runningProcessId is int processId))
            {
                ForegroundDllImports.AllowSetForegroundWindow((uint)processId);
            }

            try
            {
                byte[] reply = new byte[1];
                await pipe.WriteAsync(message, timeUp).ConfigureAwait(false);
                while (await pipe.ReadAsync(reply, timeUp).ConfigureAwait(false) == 1)
                {
                    switch (reply[0])
                    {
                        case kTakenReply:
                            if (sendAttachment != null)
                            {
                                await this.StayForAttachmentAsync(pipe).ConfigureAwait(false);
                            }

                            return true;

                        case kSendAttachmentReply when (sendAttachment != null) && (runningProcessId is int receiverId):
                            await TrySendAttachmentAsync(sendAttachment, receiverId, timeUp).ConfigureAwait(false);
                            await pipe.WriteAsync(new byte[] { kAttachmentDone }, timeUp).ConfigureAwait(false);
                            break;

                        default:
                            return false;
                    }
                }

                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }

        private static int? FindServerProcessId (SafePipeHandle pipe)
        {
            if (OperatingSystem.IsWindows())
            {
                return PipeDllImports.GetNamedPipeServerProcessId(pipe, out uint id) ? (int)id : null;
            }

            return OperatingSystem.IsMacOS() ? SocketDllImports.FindPeerProcessIdOnMac(pipe) : SocketDllImports.FindPeerProcessIdOnLinux(pipe);
        }

        private static async Task TrySendAttachmentAsync (Func<int, Task> sendAttachment, int runningProcessId, CancellationToken timeUp)
        {
            try
            {
                await sendAttachment(runningProcessId).WaitAsync(timeUp).ConfigureAwait(false);
            }
            catch (Exception exc) when (exc is not OperationCanceledException)
            {
                // The arguments and folder are still worth having
                Logger.LogError($"{kLogTag} This launch goes to the running copy without what came with it, which could not be sent", exc);
            }
        }

        private async Task StayForAttachmentAsync (NamedPipeClientStream pipe)
        {
            // An attachment can be an object that lives in this process, which the running copy only has a way to call. It says
            //  so once its event handlers have returned (kAttachmentHandledReply, the only thing left for it to send), and until
            //  then this process has to be here to be called.
            using var limit = new CancellationTokenSource(this.StuckClientLimit);
            try
            {
                await pipe.ReadAsync(new byte[1], limit.Token).ConfigureAwait(false);
            }
            catch (Exception exc) when (exc is OperationCanceledException or IOException)
            {
                // Long enough, or gone
            }
        }

        // ------ The first copy's side

        private eListenResult TryStartListening ()
            => OperatingSystem.IsWindows() ? this.TryStartListeningOnWindows() : this.TryStartListeningOnUnix();

        private eListenResult TryStartListeningOnWindows ()
        {
            try
            {
                this.StartListening();
                return eListenResult.Listening;
            }
            catch (Exception exc) when (exc is UnauthorizedAccessException or IOException)
            {
                return eListenResult.NameIsTaken;
            }
        }

        [UnsupportedOSPlatform("windows")]
        private eListenResult TryStartListeningOnUnix ()
        {
            UnixInstanceLock? instanceLock = null;
            try
            {
                instanceLock = UnixInstanceLock.TryTake(this.PipeName);
                if (instanceLock == null)
                {
                    return eListenResult.NameIsTaken;
                }

                this.StartListening();
                m_unixLock = instanceLock;
                return eListenResult.Listening;
            }
            catch (UnauthorizedAccessException) when ((instanceLock == null) && UnixInstanceLock.HasLockFile(this.PipeName))
            {
                // Made by another user's copy, in a way that leaves no telling whether it still runs
                return eListenResult.AccessDenied;
            }
            catch (Exception exc) when (exc is UnauthorizedAccessException or IOException or SocketException or ArgumentException)
            {
                instanceLock?.Dispose();
                Logger.LogError($"{kLogTag} '{m_config.AppKey}' is starting without knowing whether it already runs, and won't hear of other launches, since {this.PipeName} can't be used", exc);
                return eListenResult.NotPossible;
            }
        }

        private void StartListening ()
        {
            const int kPipeBufferSize = 4096;
            m_pipe = new NamedPipeServerStream(
                this.PipeName,
                PipeDirection.InOut,
                maxNumberOfServerInstances: 1,
                PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly,
                kPipeBufferSize,
                kPipeBufferSize
            );

            _ = this.ListenAsync(m_pipe, m_closing.Token);
        }

        private async Task ListenAsync (NamedPipeServerStream pipe, CancellationToken closing)
        {
            TimeSpan kPauseAfterFailure = TimeSpan.FromMilliseconds(50);
            while (!closing.IsCancellationRequested)
            {
                try
                {
                    await pipe.WaitForConnectionAsync(closing).ConfigureAwait(false);
                    await this.ServeAsync(pipe, closing).ConfigureAwait(false);
                    FreeForNextLaunch(pipe);
                }
                catch (Exception exc)
                {
                    if (closing.IsCancellationRequested)
                    {
                        return;
                    }

                    // Whatever a launch did, the app goes on and so does listening for the next one
                    Logger.LogInfo($"{kLogTag} [WARNING] The connection to another launch failed: {exc.Message}");
                    FreeForNextLaunch(pipe);
                    await Task.Delay(kPauseAfterFailure, CancellationToken.None).ConfigureAwait(false);
                }
            }
        }

        /// <summary>Lets go of whoever is connected, if anybody is, so the pipe can be waited on again</summary>
        internal static void FreeForNextLaunch (NamedPipeServerStream pipe)
        {
            try
            {
                pipe.Disconnect();
            }
            catch (ObjectDisposedException)
            {
                // Closing
            }
            catch (Exception exc) when (exc is InvalidOperationException or IOException)
            {
                // A client that connected and left between the pipe being made and the first wait on it. .NET never saw it
                //  connect, so it refuses to disconnect it, but Windows fails every later wait (ERROR_NO_DATA) until somebody
                //  does. Without this, an app that two launches raced for could go on running and never hear of another.
                //
                // The Mac and Linux have nothing to let go of: a client there is a socket of its own, and the next wait takes the
                //  next one.
                if (OperatingSystem.IsWindows())
                {
                    PipeDllImports.DisconnectNamedPipe(pipe.SafePipeHandle);
                }
            }
        }

        private async Task ServeAsync (NamedPipeServerStream pipe, CancellationToken closing)
        {
            // 1. Read what it was started with
            ReceivedLaunch received;
            using (var readLimit = CancellationTokenSource.CreateLinkedTokenSource(closing))
            {
                readLimit.CancelAfter(this.StuckClientLimit);
                received = await ReadLaunchAsync(pipe, readLimit.Token).ConfigureAwait(false);
            }

            (AnotherLaunchEventArgs? launchArgs, bool hasAttachment, string? startupToken) = received;
            if (launchArgs == null)
            {
                Logger.LogInfo($"{kLogTag} [WARNING] Something that isn't a launch was sent to this app, and was dropped");
                return;
            }

            // 2. From here the other copy only waits, apart from saying when its attachment is sent. So besides that one byte,
            //     a read finishes when it has gone.
            using var doneWatching = CancellationTokenSource.CreateLinkedTokenSource(closing);
            var attachmentDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            Task clientLeft = WatchClientAsync(pipe, attachmentDone, doneWatching.Token);
            try
            {
                // On the Mac and Linux launches line up with what they sent, so one can have given up before its turn. What it does
                //  next is already decided, as in step 4.
                if (clientLeft.IsCompleted)
                {
                    Logger.LogInfo($"{kLogTag} [WARNING] A launch gave up before its turn");
                    return;
                }

                if (hasAttachment && (this.ReceiveAttachment != null))
                {
                    try
                    {
                        launchArgs = await this.ReceiveAttachment(launchArgs, LetAttachmentBeSentAsync).ConfigureAwait(false);
                    }
                    catch (Exception exc) when (!closing.IsCancellationRequested)
                    {
                        Logger.LogError($"{kLogTag} What came with a launch could not be received, so the launch goes on without it", exc);
                    }
                }

                // 3. Give it to the UI thread, for as long as the other copy is waiting
                var launch = new WaitingLaunch(launchArgs, startupToken);
                if (await Task.WhenAny(m_runOnUIThread.Task, clientLeft).ConfigureAwait(false) == clientLeft)
                {
                    Logger.LogInfo($"{kLogTag} [WARNING] A launch gave up before the app was listening for them");
                    return;
                }

                Action<Action> runOnUIThread = await m_runOnUIThread.Task.ConfigureAwait(false);
                runOnUIThread(() => this.Deliver(launch));
                await Task.WhenAny(launch.Taken, clientLeft).ConfigureAwait(false);

                // 4. Gone first means its app has already decided what to do about it, so it must not be raised late
                if (launch.TryGiveUp())
                {
                    Logger.LogInfo($"{kLogTag} [WARNING] A launch gave up before the UI thread got to it");
                    return;
                }

                // 5. Answer. One that sent an attachment stays until the handlers are done with it, and is told when they are.
                Task tooLong = Task.Delay(this.StuckClientLimit, doneWatching.Token);
                await pipe.WriteAsync(new byte[] { kTakenReply }, closing).ConfigureAwait(false);
                if (hasAttachment && (await Task.WhenAny(launch.Raised, clientLeft, tooLong).ConfigureAwait(false) == launch.Raised))
                {
                    await pipe.WriteAsync(new byte[] { kAttachmentHandledReply }, closing).ConfigureAwait(false);
                }

                // 6. The other copy is always the one to leave. Disconnecting throws away whatever it hasn't read yet, and a copy
                //     that never saw its answer would hand the same launch over again.
                await Task.WhenAny(clientLeft, tooLong).ConfigureAwait(false);
            }
            finally
            {
                // The read has to be over before the pipe is used for anybody else
                doneWatching.Cancel();
                await clientLeft.ConfigureAwait(false);
            }

            async Task LetAttachmentBeSentAsync ()
            {
                await pipe.WriteAsync(new byte[] { kSendAttachmentReply }, closing).ConfigureAwait(false);
                await Task.WhenAny(attachmentDone.Task, clientLeft, Task.Delay(this.StuckClientLimit, doneWatching.Token)).ConfigureAwait(false);
            }
        }

        private static async Task<ReceivedLaunch> ReadLaunchAsync (NamedPipeServerStream pipe, CancellationToken timeUp)
        {
            byte[] header = new byte[LaunchMessage.kHeaderSize];
            await pipe.ReadExactlyAsync(header, timeUp).ConfigureAwait(false);
            if (!LaunchMessage.TryReadHeader(header, out int bodySize))
            {
                return default;
            }

            byte[] body = new byte[bodySize];
            await pipe.ReadExactlyAsync(body, timeUp).ConfigureAwait(false);
            return LaunchMessage.TryReadBody(body, out AnotherLaunchEventArgs? launch, out bool hasAttachment, out string? startupToken)
                ? new ReceivedLaunch(launch, hasAttachment, startupToken)
                : default;
        }

        private static async Task WatchClientAsync (NamedPipeServerStream pipe, TaskCompletionSource attachmentDone, CancellationToken doneWatching)
        {
            try
            {
                byte[] received = new byte[1];
                if (await pipe.ReadAsync(received, doneWatching).ConfigureAwait(false) == 1)
                {
                    attachmentDone.SetResult();
                    await pipe.ReadAsync(received, doneWatching).ConfigureAwait(false);
                }
            }
            catch (Exception exc) when (exc is OperationCanceledException or IOException or ObjectDisposedException)
            {
                // All of these are also the end of watching
            }
        }

        private void Deliver (WaitingLaunch launch)
        {
            EventHandler<AnotherLaunchEventArgs>? handlers = this.AnotherLaunchArrived;
            if ((handlers != null) && launch.TryTake())
            {
                try
                {
                    if (launch.StartupToken != null)
                    {
                        this.UseStartupToken?.Invoke(launch.StartupToken);
                    }

                    handlers(this, launch.Args);
                }
                finally
                {
                    launch.SetRaised();
                }
            }
        }

        // ===========[ Subclasses/structs ]===================================

        private enum eOutcome
        {
            Claimed,
            HandedOver,
            Unanswered,
        }

        private enum eListenResult
        {
            Listening,

            /// <summary>Another copy has it</summary>
            NameIsTaken,

            /// <summary>Another user's copy has it, or had it</summary>
            AccessDenied,

            /// <summary>Copies can't find each other here at all. That is no reason to keep an app from starting.</summary>
            NotPossible,
        }

        private readonly record struct Attempt (eOutcome Outcome, UnansweredLaunch Unanswered = default);

        private readonly record struct ReceivedLaunch (AnotherLaunchEventArgs? Args, bool HasAttachment, string? StartupToken);

        /// <summary>
        /// A launch on its way to the UI thread. Exactly one of taking it and giving it up happens, whichever thread is first.
        /// </summary>
        private sealed class WaitingLaunch
        {
            private readonly TaskCompletionSource m_taken = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource m_raised = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            private int m_isSettled;

            public WaitingLaunch (AnotherLaunchEventArgs args, string? startupToken)
            {
                this.Args = args;
                this.StartupToken = startupToken;
            }

            public AnotherLaunchEventArgs Args { get; }
            public string? StartupToken { get; }

            /// <summary>The UI thread has it, and is about to raise the event</summary>
            public Task Taken => m_taken.Task;

            /// <summary>The event's handlers have returned</summary>
            public Task Raised => m_raised.Task;

            public bool TryTake ()
            {
                if (!this.TrySettle())
                {
                    return false;
                }

                m_taken.SetResult();
                return true;
            }

            public void SetRaised () => m_raised.SetResult();

            public bool TryGiveUp () => this.TrySettle();

            private bool TrySettle () => Interlocked.Exchange(ref m_isSettled, 1) == 0;
        }

        private static class PipeDllImports
        {
            [DllImport("kernel32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool GetNamedPipeServerProcessId (SafePipeHandle pipe, out uint serverProcessId);

            [DllImport("kernel32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool DisconnectNamedPipe (SafePipeHandle pipe);
        }

        /// <summary>Who is at the other end of a socket, which is what a pipe is on the Mac and Linux</summary>
        private static class SocketDllImports
        {
            public static int? FindPeerProcessIdOnMac (SafePipeHandle socket)
            {
                // SOL_LOCAL and LOCAL_PEERPID in sys/un.h
                const int kLevel = 0;
                const int kPeerProcessId = 2;
                int[] processId = new int[1];
                uint size = sizeof(int);
                return (getsockopt(socket, kLevel, kPeerProcessId, processId, ref size) == 0) ? AsProcessId(processId[0]) : null;
            }

            public static int? FindPeerProcessIdOnLinux (SafePipeHandle socket)
            {
                // SOL_SOCKET and SO_PEERCRED, which gives the process, user, and group ids. See man 7 unix.
                const int kLevel = 1;
                const int kPeerCredentials = 17;
                int[] credentials = new int[3];
                uint wholeSize = (uint)credentials.Length * sizeof(int);
                uint size = wholeSize;
                return (getsockopt(socket, kLevel, kPeerCredentials, credentials, ref size) == 0) && (size == wholeSize) ? AsProcessId(credentials[0]) : null;
            }

            // 0 is a process in another container, whose id means nothing here
            private static int? AsProcessId (int id) => (id > 0) ? id : null;

            [DllImport("libc", SetLastError = true)]
            private static extern int getsockopt (SafePipeHandle socket, int level, int name, [Out] int[] value, ref uint size);
        }

        private static class ForegroundDllImports
        {
            [DllImport("user32.dll", SetLastError = true)]
            [return: MarshalAs(UnmanagedType.Bool)]
            public static extern bool AllowSetForegroundWindow (uint processId);
        }
    }
}
