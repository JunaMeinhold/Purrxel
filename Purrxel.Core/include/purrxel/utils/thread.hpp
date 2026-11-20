#ifndef HEXA_UTILS_UTILS_THREAD_HPP
#define HEXA_UTILS_UTILS_THREAD_HPP

#include "common.hpp"

#if HEXA_UTILS_WINDOWS
#include <Windows.h>
#endif

namespace HEXA_UTILS_NAMESPACE
{
	static void SetThreadName(const std::string& name)
	{
#if defined(_WIN32)
		SetThreadDescription(GetCurrentThread(), std::wstring(name.begin(), name.end()).c_str());
#elif defined(__linux__) || defined(__APPLE__)
		pthread_setname_np(pthread_self(), name.c_str());
#endif
	}
}

#endif