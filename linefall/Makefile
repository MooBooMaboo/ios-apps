# make play   build and run the desktop version (needs libsdl2-dev)
# make test   physics checks, then a bot flies the game headless
CXX ?= clang++
FLAGS = -std=c++17 -O3 -march=x86-64-v3 -ffast-math -Wall
CORE = $(addprefix src/,game.cpp player.cpp city.cpp render.cpp audio.cpp)
HDR = $(wildcard src/*.h)

play: build/linefall
	./build/linefall
test: build/test_physics build/linefall-headless
	./build/test_physics
	./build/linefall-headless build 180 0
build/linefall: src/platform/desktop.cpp $(CORE) $(HDR)
	@mkdir -p build
	$(CXX) $(FLAGS) $(shell sdl2-config --cflags) -o $@ $< $(CORE) $(shell sdl2-config --libs) -lpthread
build/linefall-headless: src/platform/headless.cpp $(CORE) $(HDR)
	@mkdir -p build
	$(CXX) $(FLAGS) -o $@ $< $(CORE) -lpthread
build/test_physics: tests/test_physics.cpp src/player.cpp src/city.cpp $(HDR)
	@mkdir -p build
	$(CXX) -std=c++17 -O2 -march=x86-64-v3 -Wall -o $@ $(filter %.cpp,$^)
clean:
	rm -rf build
.PHONY: play test clean
