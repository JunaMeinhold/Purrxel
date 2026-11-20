#ifndef HEXA_UTILS_FAST_CLOCK
#define HEXA_UTILS_FAST_CLOCK

#include "common.hpp"

namespace HEXA_UTILS_NAMESPACE
{
	class FastClock
	{
	public:
		using rep = long long;
		using period = std::nano;
		using duration = std::chrono::nanoseconds;
		using time_point = std::chrono::time_point<FastClock>;

	private:
		std::atomic<rep> current;
		std::thread updater;
		std::atomic<bool> running;
		std::atomic<duration> interval;

	public:
		FastClock();
		~FastClock();

		void Start();
		void Stop();
		void SetInterval(duration value) { interval.store(value, std::memory_order_release); }
		duration GetInterval() { return interval.load(std::memory_order_acquire); }

		time_point NowImpl() const
		{
			return time_point(duration(current.load(std::memory_order_relaxed)));
		}

		static FastClock& GetGlobal()
		{
			static FastClock clock;
			return clock;
		}

		static time_point now()
		{
			return GetGlobal().NowImpl();
		}

	private:
		void UpdateLoop();
		void Tick();
	};
}

#endif