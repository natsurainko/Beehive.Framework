using System.Diagnostics;
using Beehive.Framework.Graphics;
using Beehive.Framework.Hosting;
using Beehive.Framework.Rendering;
using Silk.NET.Windowing;

namespace Beehive.Framework.Runtime;

public class GameLoop
{
    private readonly GameTimer _timer = new();
    private readonly GameDispatcher _dispatcher;

    private readonly IFixedUpdate[]  _fixedUpdates;
    private readonly IGameUpdate[] _updates;
    
    private readonly IRenderer _renderer;
    private readonly IGraphicsSurface _graphicsSurface;
    
    private readonly double _fixedTime;
    private readonly uint _maxFixedUpdates;
    private readonly double _maxElapsedTime;
    private readonly double _timeScale;
    
    private double _fixedAccumulator = 0;
    private double _fixedTotal = 0;
    private ulong _fixedTicks = 0;
    
    private double _gameTotal = 0;
    private ulong _gameTicks = 0;

    public GameLoop(IEnumerable<IFixedUpdate> fixedUpdates, 
        IEnumerable<IGameUpdate> updates,
        IRenderer renderer,
        IGraphicsSurface graphicsSurface,
        GameDispatcher dispatcher,
        GameApplicationOptions applicationOptions)
    {
        _dispatcher = dispatcher;
        _renderer = renderer;
        _graphicsSurface = graphicsSurface;
        _fixedUpdates = fixedUpdates.ToArray();
        _updates = updates.ToArray();
        
        _fixedTime = applicationOptions.GameLoopOptions.FixedTimeStep;
        _maxFixedUpdates = applicationOptions.GameLoopOptions.MaxFixedUpdatesPerIteration;
        _maxElapsedTime = applicationOptions.GameLoopOptions.MaxElapsedTime;
        _timeScale = applicationOptions.GameLoopOptions.TimeScale;
        
        if (!double.IsFinite(_fixedTime) || _fixedTime <= 0)
            throw new ArgumentException(nameof(GameLoopOptions.FixedTimeStep));
        if (!double.IsFinite(_maxElapsedTime) || _maxElapsedTime <= 0)
            throw new ArgumentException(nameof(GameLoopOptions.MaxElapsedTime));
        if (_maxFixedUpdates == 0)
            throw new ArgumentException(nameof(GameLoopOptions.MaxFixedUpdatesPerIteration));
        if (!double.IsFinite(_timeScale) || _timeScale < 0)
            throw new ArgumentException(nameof(GameLoopOptions.TimeScale));
    }

    public void Tick(IWindow view, CancellationToken shutdownToken)
    {
        if (view.IsClosing) return;
        if (shutdownToken.IsCancellationRequested)
        {
            view.Close();
            return;
        }
        
        view.DoEvents();
        if (view.IsClosing || shutdownToken.IsCancellationRequested) return;
        
        _dispatcher.ExecutePending();
        if (view.IsClosing || shutdownToken.IsCancellationRequested) return;
        
        // Do Timer
        var clockSample = _timer.Sample();
        var scaledDelta = Math.Min(clockSample.Elapsed, _maxElapsedTime) * _timeScale;

        #region Fixed Updates
        {
            _fixedAccumulator += scaledDelta;

            var stepCount = 0;
            while (_fixedAccumulator >= _fixedTime && stepCount < _maxFixedUpdates)
            {
                _fixedAccumulator -= _fixedTime;
                _fixedTotal += _fixedTime;
                _fixedTicks++;

                FixedUpdateTime updateTime = new(_fixedTime, _fixedTotal, _fixedTicks);
                foreach (var fixedUpdate in _fixedUpdates)
                {
                    fixedUpdate.FixedUpdate(in updateTime);
                }

                stepCount++;
                if (view.IsClosing || shutdownToken.IsCancellationRequested) return;
            }

            if (stepCount == _maxFixedUpdates && _fixedAccumulator >= _fixedTime)
            {
                // Discarded multiple complete FixedUpdate cycles
                _fixedAccumulator %= _fixedTime;
            }
        }
        #endregion

        #region Game Updates
        {
            _gameTotal += scaledDelta;
            _gameTicks++;

            GameUpdateTime updateTime = new(scaledDelta, _gameTotal, clockSample.Elapsed, clockSample.Total, _gameTicks);
            foreach (var gameUpdate in _updates)
            {
                gameUpdate.Update(in updateTime);
            }

            // Render-side updates run after gameplay updates, using the same time sample.
            _renderer.Update(in updateTime);
        }
        #endregion
        
        if (view.WindowState != WindowState.Minimized)
        {
            _renderer.Render();
        }
        
        _graphicsSurface.Present();
    }
    
    internal void Start()
    {
        _fixedAccumulator = 0;

        _fixedTotal = 0;
        _fixedTicks = 0;

        _gameTotal = 0;
        _gameTicks = 0;

        _timer.Reset();
    }

    internal void Stop()
    {
        _dispatcher.Complete();
    }
}
