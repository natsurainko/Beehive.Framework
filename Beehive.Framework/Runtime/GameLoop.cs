using Beehive.Framework.Hosting.Options;
using Beehive.Framework.Rendering;
using Beehive.Framework.Windowing;
using Microsoft.Extensions.Options;
using Silk.NET.Windowing;

namespace Beehive.Framework.Runtime;

public sealed class GameLoop(
    IWindowSurface windowSurface,
    IRenderer renderer,
    GameDispatcher dispatcher,
    IEnumerable<IFixedUpdate> fixedUpdates,
    IEnumerable<IGameUpdate> updates,
    IOptions<GameLoopOptions> options)
{
    private readonly IWindow _window = windowSurface.NativeWindow;
    
    private readonly IFixedUpdate[]  _fixedUpdates = [.. fixedUpdates];
    private readonly IGameUpdate[] _updates = [.. updates];
    
    private readonly GameTimer _timer = new();
    
    private readonly double _fixedTime = options.Value.FixedTimeStep;
    private readonly uint _maxFixedUpdates = options.Value.MaxFixedUpdatesPerIteration;
    private readonly double _maxElapsedTime = options.Value.MaxElapsedTime;
    private readonly double _timeScale = options.Value.TimeScale;
    
    private double _fixedAccumulator = 0;
    private double _fixedTotal = 0;
    private ulong _fixedTicks = 0;
    
    private double _gameTotal = 0;
    private ulong _gameTicks = 0;

    public void Tick(CancellationToken shutdownToken)
    {
        if (_window.IsClosing) return;
        if (shutdownToken.IsCancellationRequested)
        {
            _window.Close();
            return;
        }
        
        _window.DoEvents();
        if (_window.IsClosing || shutdownToken.IsCancellationRequested) return;
        
        dispatcher.ExecutePending();
        if (_window.IsClosing || shutdownToken.IsCancellationRequested) return;
        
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
                if (_window.IsClosing || shutdownToken.IsCancellationRequested) return;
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
            renderer.Update(in updateTime);
        }
        #endregion
        
        if (_window.WindowState != WindowState.Minimized)
            renderer.Render();
        
        windowSurface.Present();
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
        dispatcher.Complete();
    }
}
