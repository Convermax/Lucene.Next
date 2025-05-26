using Org.Apache.Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public sealed class TaskExecutor
{
    private readonly Executor executor;
    /// <summary>
    /// Creates a TaskExecutor instance
    /// </summary>
    /// <param name = "executor">the executor to be used for running tasks concurrently</param>
    public TaskExecutor(Executor executor)
    {
        Objects.RequireNonNull(executor, "Executor is null");
        this.executor = ((r) =>
        {
            try
            {
                executor.Execute(r);
            }
            catch (RejectedExecutionException rejectedExecutionException)
            {
                // execute directly on the current thread in case of rejection to ensure a rejecting
                // executor only reduces parallelism and does not
                // result in failure
                r.Run();
            }
        });
    }

    /// <summary>
    /// Execute all the callables provided as an argument, wait for them to complete and return the
    /// obtained results. If an exception is thrown by more than one callable, the subsequent ones will
    /// be added as suppressed exceptions to the first one that was caught.
    /// </summary>
    /// <param name = "callables">the callables to execute</param>
    /// <returns>a list containing the results from the tasks execution</returns>
    /// <param name = "<T>">the return type of the task execution</param>
    public IList<T> InvokeAll<T>(Collection<Callable<T>> callables)
    {
        TaskGroup<T> taskGroup = new TaskGroup(callables);
        return taskGroup.InvokeAll(executor);
    }

    public override string ToString()
    {
        return "TaskExecutor(" + "executor=" + executor + ')';
    }

    /// <summary>
    /// Holds all the sub-tasks that a certain operation gets split into as it gets parallelized and
    /// exposes the ability to invoke such tasks and wait for them all to complete their execution and
    /// provide their results. Additionally, if one task throws an exception, all other tasks from the
    /// same group are cancelled, to avoid needless computation as their results would not be exposed
    /// anyways. Creates one {@link FutureTask} for each {@link Callable} provided
    /// </summary>
    /// <param name = "<T>">the return type of all the callables</param>
    private sealed class TaskGroup<T>
    {
        private readonly IList<RunnableFuture<T>> futures;
        internal TaskGroup(Collection<Callable<T>> callables)
        {
            IList<RunnableFuture<T>> tasks = new List(callables.Count);
            foreach (Callable<T> callable in callables)
            {
                tasks.Add(CreateTask(callable));
            }

            this.futures = Collections.UnmodifiableList(tasks);
        }

        internal RunnableFuture<T> CreateTask(Callable<T> callable)
        {
            return new AnonymousFutureTask(callable, this);
        }

        private sealed class AnonymousFutureTask : FutureTask
        {
            private readonly AtomicBoolean startedOrCancelled = new AtomicBoolean(false);
            public void Run()
            {
                if (startedOrCancelled.CompareAndSet(false, true))
                {
                    base.Run();
                }
            }

            protected void SetException(Exception t)
            {
                base.SetException(t);
                this.pclass.CancelAll();
            }

            public bool Cancel(bool mayInterruptIfRunning)
            {
                if (!(mayInterruptIfRunning == false))
                    Debug.Fail("cancelling tasks that are running is not supported");
                /*
                 Future#get (called in invokeAll) throws CancellationException when invoked against a running task that has been cancelled but
                 leaves the task running. We rather want to make sure that invokeAll does not leave any running tasks behind when it returns.
                 Overriding cancel ensures that tasks that are already started will complete normally once cancelled, and Future#get will
                 wait for them to finish instead of throwing CancellationException. A cleaner way would have been to override FutureTask#get and
                 make it wait for cancelled tasks, but FutureTask#awaitDone is private. Tasks that are cancelled before they are started will be no-op.
                 */
                if (startedOrCancelled.CompareAndSet(false, true))
                {
                    // task is cancelled hence it has no results to return. That's fine: they would be
                    // ignored anyway.
                    Set(null);
                    return true;
                }

                return false;
            }

            private readonly object callable;
            private readonly TaskGroup pclass;
            public AnonymousFutureTask(object callable, TaskGroup pclass) : base(callable)
            {
                this.callable = callable;
                this.pclass = pclass;
            }
        }

        internal IList<T> InvokeAll(Executor executor)
        {
            int count = futures.Count;
            // taskId provides the first index of an un-executed task in #futures
            AtomicInt32 taskId = new AtomicInt32(0);
            // we fork execution count - 1 tasks to execute at least one task on the current thread to
            // minimize needless forking and blocking of the current thread
            if (count > 1)
            {
                Runnable work = (() =>
                {
                    int id = taskId.GetAndIncrement();
                    if (id < count)
                    {
                        futures[id].Run();
                    }
                });
                for (int j = 0; j < count - 1; j++)
                {
                    executor.Execute(work);
                }
            }

            // try to execute as many tasks as possible on the current thread to minimize context
            // switching in case of long running concurrent
            // tasks as well as dead-locking if the current thread is part of #executor for executors that
            // have limited or no parallelism
            int id;
            while ((id = taskId.GetAndIncrement()) < count)
            {
                futures[id].Run();
                if (id >= count - 1)
                {
                    // save redundant CAS in case this was the last task
                    break;
                }
            }

            Exception exc = null;
            IList<T> results = new List(count);
            for (int i = 0; i < count; i++)
            {
                Future<T> future = futures[i];
                try
                {
                    results.Add(future.Get());
                }
                catch (InterruptedException e)
                {
                    exc = IOUtils.UseOrSuppress(exc, new ThreadInterruptedException(e));
                }
                catch (ExecutionException e)
                {
                    exc = IOUtils.UseOrSuppress(exc, e.GetCause());
                }
            }

            if (!(AssertAllFuturesCompleted()))
                Debug.Fail("Some tasks are still running?");
            if (exc != null)
            {
                throw IOUtils.RethrowAlways(exc);
            }

            return results;
        }

        private bool AssertAllFuturesCompleted()
        {
            foreach (RunnableFuture<T> future in futures)
            {
                if (future.IsDone() == false)
                {
                    return false;
                }
            }

            return true;
        }

        private void CancelAll()
        {
            foreach (Future<T> future in futures)
            {
                future.Cancel(false);
            }
        }
    }
}