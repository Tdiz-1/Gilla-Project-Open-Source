// ORIGINAL PROJECT ATTRIBUTION
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Reconstructed for the restored project from the shipped build's metadata (no method bodies survived).
// Background work with a ceiling: at most Most jobs run at once on the thread pool (the Quest has few
// cores and the render/XR threads need them), the rest wait in line. Counts what ran and how long it
// took, for the debug pages. Work given here must not touch Unity objects.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

public static class GillaThreads
{
    // Leave the main, render and XR threads their cores; one job at a time on small devices.
    public static readonly int Most = Math.Max(1, Math.Min(3, Environment.ProcessorCount - 3));
    private static readonly Limited scheduler = new Limited(Most);
    private static readonly TaskFactory factory = new TaskFactory(CancellationToken.None,
        TaskCreationOptions.DenyChildAttach, TaskContinuationOptions.None, scheduler);

    public static TaskScheduler Scheduler { get { return scheduler; } }

    public static Task<T> Run<T>(Func<T> work)
    {
        return factory.StartNew(work);
    }

    // Dropped (cancelled) if the token fires before the work began.
    public static Task<T> Run<T>(Func<T> work, CancellationToken drop)
    {
        return factory.StartNew(work, drop, TaskCreationOptions.DenyChildAttach, scheduler);
    }

    public static Task Run(Action work)
    {
        return factory.StartNew(work);
    }

    public static int Running { get { return Volatile.Read(ref scheduler.busy); } }

    public static int Waiting
    {
        get
        {
            lock (scheduler.queue) return scheduler.queue.Count;
        }
    }

    public static int MostWaiting { get { return Volatile.Read(ref scheduler.mostWaiting); } }

    // How many jobs finished, their total and their longest time in milliseconds.
    public static (int count, double ms, double longest) Done
    {
        get
        {
            lock (scheduler.queue) return (scheduler.done, scheduler.ms, scheduler.longest);
        }
    }

    public static void ClearCounts()
    {
        lock (scheduler.queue)
        {
            scheduler.done = 0;
            scheduler.ms = 0;
            scheduler.longest = 0;
            scheduler.mostWaiting = 0;
        }
    }

    private sealed class Limited : TaskScheduler
    {
        internal readonly LinkedList<Task> queue = new LinkedList<Task>();
        private readonly int most;
        internal int draining;
        internal int busy;
        internal int done;
        internal int mostWaiting;
        internal double ms;
        internal double longest;

        public Limited(int most)
        {
            this.most = most < 1 ? 1 : most;
        }

        public override int MaximumConcurrencyLevel { get { return most; } }

        protected override void QueueTask(Task task)
        {
            lock (queue)
            {
                queue.AddLast(task);
                if (queue.Count > mostWaiting) mostWaiting = queue.Count;
                if (draining >= most) return;
                draining++;
            }
            ThreadPool.UnsafeQueueUserWorkItem(_ => Drain(), null);
        }

        // One pool thread keeps taking jobs till the line is empty, then gives its place back.
        private void Drain()
        {
            Stopwatch watch = new Stopwatch();
            while (true)
            {
                Task next;
                lock (queue)
                {
                    if (queue.Count == 0)
                    {
                        draining--;
                        return;
                    }
                    next = queue.First.Value;
                    queue.RemoveFirst();
                }
                Interlocked.Increment(ref busy);
                watch.Restart();
                try
                {
                    TryExecuteTask(next);
                }
                finally
                {
                    watch.Stop();
                    Interlocked.Decrement(ref busy);
                    double took = watch.Elapsed.TotalMilliseconds;
                    lock (queue)
                    {
                        done++;
                        ms += took;
                        if (took > longest) longest = took;
                    }
                }
            }
        }

        // Only run inline on a thread that's already one of ours (so the ceiling holds).
        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
        {
            if (Thread.CurrentThread.IsThreadPoolThread == false) return false;
            if (Volatile.Read(ref busy) == 0) return false;
            if (taskWasPreviouslyQueued && !TryDequeue(task)) return false;
            return TryExecuteTask(task);
        }

        protected override bool TryDequeue(Task task)
        {
            lock (queue) return queue.Remove(task);
        }

        protected override IEnumerable<Task> GetScheduledTasks()
        {
            bool taken = false;
            try
            {
                Monitor.TryEnter(queue, ref taken);
                if (taken) return new List<Task>(queue);
                throw new NotSupportedException();
            }
            finally
            {
                if (taken) Monitor.Exit(queue);
            }
        }
    }
}
