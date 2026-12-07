ifeq ($(OS),Windows_NT)
	BIN		 := ./MiUD.exe
	RUNTIME  := win-x64
else
	BIN		 := ./MiUD
	RUNTIME  := linux-x64
endif

PROJ     := MiUD/MiUD.csproj
WDIR_BIN := MiUD/bin/Debug/net10.0
WDIR_PUB := MiUD/bin/Release/net10.0/$(RUNTIME)/publish

build-r:
	dotnet build $(PROJ) -c Release --no-restore
build:
	dotnet build $(PROJ) -c Debug   --no-restore
restore:
	dotnet restore $(PROJ)

pub:
	dotnet publish $(PROJ) -r $(RUNTIME) -c Release --self-contained

run:		build
	cd $(WDIR_BIN) && $(BIN) $(a)
run-h:	build
	cd $(WDIR_BIN) && $(BIN) -?
run-v:		build
	cd $(WDIR_BIN) && $(BIN) -!

test:
	cd $(WDIR_BIN) && $(BIN) $(a)

test-p:
	cd $(WDIR_PUB) && $(BIN) $(a)
