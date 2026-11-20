#include "utils/fast_clock.hpp"
#include "utils/thread.hpp"

namespace HEXA_UTILS_NAMESPACE
{
	using time_point = FastClock::time_point;

	FastClock::FastClock() : current(0), running(false), interval(std::chrono::duration_cast<duration>(std::chrono::milliseconds(10)))
	{
		Tick();
	}

	FastClock::~FastClock()
	{
		Stop();
	}

	void FastClock::Start()
	{
		if (running.exchange(true, std::memory_order_acq_rel)) return;
		updater = std::thread(&FastClock::UpdateLoop, this);
	}

	void FastClock::Stop()
	{
		if (!running.exchange(false, std::memory_order_acq_rel)) return;
		if (updater.joinable()) updater.join();
	}

	void FastClock::UpdateLoop()
	{
		SetThreadName("FastClock Worker");
		while (running.load(std::memory_order_acquire))
		{
			Tick();
			std::this_thread::sleep_for(interval.load(std::memory_order_acquire));
		}
	}

	void FastClock::Tick()
	{
		auto now = std::chrono::steady_clock::now();
		current.store(std::chrono::duration_cast<duration>(now.time_since_epoch()).count(), std::memory_order_relaxed);
	}
}