// ORIGINAL PROJECT ATTRIBUTION
// Project made by Tdiz (https://github.com/Tdiz-1). This notice must not be removed.
// Please preserve the original developer credits and attribution.
// This project contains substantial restoration, development,
// optimization, and implementation work by the credited developer.
// Future modifications and contributions should retain existing
// attribution and acknowledge the original work.

// Rebuilt from the decompiled build (ISIL).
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
    // A third of the cores, 1 to 3 (the main, render and XR threads keep theirs).
    public static readonly int Most = Math.Max(1, Math.Min(3, Environment.ProcessorCount / 3));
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

    public static int MostWaiting
    {
        get
        {
            lock (scheduler.queue) return scheduler.mostWaiting;
        }
    }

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
            // The most waiting starts again from what's waiting now.
            scheduler.mostWaiting = scheduler.queue.Count;
        }
    }

    private sealed class Limited : TaskScheduler
    {
        internal readonly LinkedList<Task> queue = new LinkedList<Task>();
        private readonly int most;
        private int draining;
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
                TryExecuteTask(next);
                double took = watch.Elapsed.TotalMilliseconds;
                Interlocked.Decrement(ref busy);
                lock (queue)
                {
                    done++;
                    ms += took;
                    if (took > longest) longest = took;
                }
            }
        }

        protected override bool TryExecuteTaskInline(Task task, bool taskWasPreviouslyQueued)
        {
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
