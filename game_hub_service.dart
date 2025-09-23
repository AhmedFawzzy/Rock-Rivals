import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'package:signalr_netcore_client/signalr_client.dart';
import 'package:shared_preferences/shared_preferences.dart';

/// Rock Rivals GameHub Service - Dart Version
/// Provides real-time communication with the Rock Rivals SignalR Hub
class GameHubService {
  final String baseUrl;
  final String hubUrl;
  String? authToken;
  HubConnection? connection;
  bool isReconnecting = false;
  int reconnectAttempts = 0;
  final int maxReconnectAttempts = 5;

  // Current state
  Player? currentPlayer;
  GameRoom? currentGameRoom;

  // Event controllers
  final StreamController<bool> _connectionStateController = StreamController<bool>.broadcast();
  final StreamController<GameRoom> _gameCreatedController = StreamController<GameRoom>.broadcast();
  final StreamController<Player> _playerJoinedController = StreamController<Player>.broadcast();
  final StreamController<String> _playerLeftController = StreamController<String>.broadcast();
  final StreamController<String> _playerDisconnectedController = StreamController<String>.broadcast();
  final StreamController<GameRoom> _gameRoomUpdatedController = StreamController<GameRoom>.broadcast();
  final StreamController<List<Category>> _categoriesSelectedController = StreamController<List<Category>>.broadcast();
  final StreamController<GameRoom> _gameStartedController = StreamController<GameRoom>.broadcast();
  final StreamController<TurnStartedData> _turnStartedController = StreamController<TurnStartedData>.broadcast();
  final StreamController<Question> _questionSelectedController = StreamController<Question>.broadcast();
  final StreamController<PlayerAnsweredData> _playerAnsweredController = StreamController<PlayerAnsweredData>.broadcast();
  final StreamController<dynamic> _correctAnswerRevealedController = StreamController<dynamic>.broadcast();
  final StreamController<dynamic> _questionEndedController = StreamController<dynamic>.broadcast();
  final StreamController<String> _errorController = StreamController<String>.broadcast();
  final StreamController<Player> _gameJoinedController = StreamController<Player>.broadcast();
  final StreamController<NextPlayerTurnData> _nextPlayerTurnController = StreamController<NextPlayerTurnData>.broadcast();
  final StreamController<dynamic> _turnReorganizedController = StreamController<dynamic>.broadcast();
  final StreamController<void> _gameLeftController = StreamController<void>.broadcast();
  final StreamController<QuestionRepeatedData> _questionRepeatedController = StreamController<QuestionRepeatedData>.broadcast();
  final StreamController<TimerStartedData> _timerStartedController = StreamController<TimerStartedData>.broadcast();
  final StreamController<TimerUpdateData> _timerUpdateController = StreamController<TimerUpdateData>.broadcast();
  final StreamController<TimerCancelledData> _timerCancelledController = StreamController<TimerCancelledData>.broadcast();
  final StreamController<void> _allTimersCancelledController = StreamController<void>.broadcast();
  final StreamController<PlayerTimedOutData> _playerTimedOutController = StreamController<PlayerTimedOutData>.broadcast();
  final StreamController<PhaseChangedData> _phaseChangedController = StreamController<PhaseChangedData>.broadcast();
  final StreamController<List<Question>> _categoryQuestionsLoadedController = StreamController<List<Question>>.broadcast();
  final StreamController<dynamic> _gameEndedController = StreamController<dynamic>.broadcast();

  // Public streams
  Stream<bool> get connectionStateChanged => _connectionStateController.stream;
  Stream<GameRoom> get gameCreated => _gameCreatedController.stream;
  Stream<Player> get playerJoined => _playerJoinedController.stream;
  Stream<String> get playerLeft => _playerLeftController.stream;
  Stream<String> get playerDisconnected => _playerDisconnectedController.stream;
  Stream<GameRoom> get gameRoomUpdated => _gameRoomUpdatedController.stream;
  Stream<List<Category>> get categoriesSelected => _categoriesSelectedController.stream;
  Stream<GameRoom> get gameStarted => _gameStartedController.stream;
  Stream<TurnStartedData> get turnStarted => _turnStartedController.stream;
  Stream<Question> get questionSelected => _questionSelectedController.stream;
  Stream<PlayerAnsweredData> get playerAnswered => _playerAnsweredController.stream;
  Stream<dynamic> get correctAnswerRevealed => _correctAnswerRevealedController.stream;
  Stream<dynamic> get questionEnded => _questionEndedController.stream;
  Stream<String> get error => _errorController.stream;
  Stream<Player> get gameJoined => _gameJoinedController.stream;
  Stream<NextPlayerTurnData> get nextPlayerTurn => _nextPlayerTurnController.stream;
  Stream<dynamic> get turnReorganized => _turnReorganizedController.stream;
  Stream<void> get gameLeft => _gameLeftController.stream;
  Stream<QuestionRepeatedData> get questionRepeated => _questionRepeatedController.stream;
  Stream<TimerStartedData> get timerStarted => _timerStartedController.stream;
  Stream<TimerUpdateData> get timerUpdate => _timerUpdateController.stream;
  Stream<TimerCancelledData> get timerCancelled => _timerCancelledController.stream;
  Stream<void> get allTimersCancelled => _allTimersCancelledController.stream;
  Stream<PlayerTimedOutData> get playerTimedOut => _playerTimedOutController.stream;
  Stream<PhaseChangedData> get phaseChanged => _phaseChangedController.stream;
  Stream<List<Question>> get categoryQuestionsLoaded => _categoryQuestionsLoadedController.stream;
  Stream<dynamic> get gameEnded => _gameEndedController.stream;

  GameHubService({String baseUrl = 'https://www.rockrivals.app', String? authToken}) 
      : baseUrl = baseUrl,
        hubUrl = '$baseUrl/gamehub',
        authToken = authToken;

  /// Initialize the SignalR connection
  Future<void> start() async {
    try {
      final connectionBuilder = HubConnectionBuilder()
          .withUrl(hubUrl, options: HttpConnectionOptions(
            accessTokenFactory: () => Future.value(authToken),
          ))
          .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
          .configureLogging(LogLevel.information);

      connection = connectionBuilder.build();

      // Set up connection event handlers
      _setupConnectionHandlers();
      
      // Set up hub method handlers
      _setupHubHandlers();

      // Start the connection
      await connection!.start();
      print('Successfully connected to SignalR hub at $hubUrl');
      
    } catch (error) {
      print('Failed to connect to SignalR hub: $error');
      _errorController.add('Connection failed: $error');
      rethrow;
    }
  }

  /// Set up connection state handlers
  void _setupConnectionHandlers() {
    connection!.onclose = (error) async {
      print('Connection closed: ${error?.message ?? 'No error'}');
      isReconnecting = false;
      _connectionStateController.add(false);
      
      // Save game state to SharedPreferences if we have current state
      if (currentPlayer != null && currentGameRoom != null) {
        await _saveGameStateToStorage();
      }
    };

    connection!.onreconnecting = (error) {
      print('Connection reconnecting: ${error?.message ?? 'No error'}');
      isReconnecting = true;
      reconnectAttempts++;
      _connectionStateController.add(false);
    };

    connection!.onreconnected = (connectionId) async {
      print('Connection reconnected: $connectionId');
      isReconnecting = false;
      reconnectAttempts = 0;
      _connectionStateController.add(true);
      
      // Try to restore game state and rejoin
      await _handleReconnection();
    };
  }

  /// Set up hub method event handlers
  void _setupHubHandlers() {
    // Game Creation Events
    connection!.on('GameCreated', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final data = args[0] as Map<String, dynamic>;
        print('GameCreated: $data');
        try {
          currentPlayer = Player.fromJson(data['player']);
          currentGameRoom = GameRoom.fromJson(data['gameRoom']);
          _gameCreatedController.add(currentGameRoom!);
        } catch (error) {
          print('Error processing GameCreated data: $error');
          _errorController.add('Failed to process game creation: $error');
        }
      }
    });

    // Player Events
    connection!.on('PlayerJoined', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final player = Player.fromJson(args[0] as Map<String, dynamic>);
        print('PlayerJoined event received: $player');
        if (currentGameRoom != null) {
          currentGameRoom!.players.add(player);
          print('Added player to CurrentGameRoom. Total players: ${currentGameRoom!.players.length}');
        }
        _playerJoinedController.add(player);
      }
    });

    connection!.on('GameJoined', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final data = args[0] as Map<String, dynamic>;
        print('GameJoined: $data');
        currentPlayer = Player.fromJson(data['player']);
        currentGameRoom = GameRoom.fromJson(data['gameRoom']);
        _gameJoinedController.add(currentPlayer!);
      }
    });

    connection!.on('PlayerLeft', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final playerId = args[0] as String;
        if (currentGameRoom != null) {
          currentGameRoom!.players.removeWhere((p) => p.id == playerId);
        }
        _playerLeftController.add(playerId);
      }
    });

    connection!.on('PlayerDisconnected', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final playerId = args[0] as String;
        if (currentGameRoom != null) {
          final player = currentGameRoom!.players.firstWhere(
            (p) => p.id == playerId,
            orElse: () => Player(id: '', name: ''),
          );
          if (player.id.isNotEmpty) {
            currentGameRoom!.players.removeWhere((p) => p.id == playerId);
            print('Player ${player.name} disconnected and removed from CurrentGameRoom. Total players: ${currentGameRoom!.players.length}');
          }
        }
        _playerDisconnectedController.add(playerId);
      }
    });

    // Game State Events
    connection!.on('GameRoomUpdated', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final gameRoom = GameRoom.fromJson(args[0] as Map<String, dynamic>);
        print('GameRoomUpdated: $gameRoom');
        currentGameRoom = gameRoom;
        _gameRoomUpdatedController.add(gameRoom);
      }
    });

    connection!.on('CategoriesSelected', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final categories = (args[0] as List).map((c) => Category.fromJson(c as Map<String, dynamic>)).toList();
        _categoriesSelectedController.add(categories);
      }
    });

    connection!.on('GameStarted', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final data = args[0] as Map<String, dynamic>;
        currentGameRoom = GameRoom.fromJson(data['gameRoom']);
        _gameStartedController.add(currentGameRoom!);
      }
    });

    connection!.on('TurnStarted', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final data = args[0] as Map<String, dynamic>;
        final turnData = TurnStartedData(
          currentPlayerId: data['currentPlayerId'] ?? '',
          timeLimit: data['timeLimit'] ?? 60,
          playerContinues: data['playerContinues'] ?? false,
          continuingPlayerName: data['continuingPlayerName'] ?? '',
        );
        _turnStartedController.add(turnData);
      }
    });

    connection!.on('QuestionSelected', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final data = args[0] as Map<String, dynamic>;
        final question = Question(
          id: data['id'] ?? 0,
          questionText: data['question'] ?? '',
          answers: (data['answers'] as List?)?.map((a) => Answer.fromJson(a as Map<String, dynamic>)).toList() ?? [],
          currentPlayerId: data['currentPlayerId'] ?? '',
        );
        _questionSelectedController.add(question);
      }
    });

    connection!.on('PlayerAnswered', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final data = args[0] as Map<String, dynamic>;
        final answerData = PlayerAnsweredData(
          playerId: data['playerId'] ?? '',
          playerName: data['playerName'] ?? '',
          isCorrect: data['isCorrect'] ?? false,
          message: data['message'] ?? '',
        );
        _playerAnsweredController.add(answerData);
      }
    });

    connection!.on('CorrectAnswerRevealed', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        _correctAnswerRevealedController.add(args[0]);
      }
    });

    connection!.on('QuestionEnded', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        _questionEndedController.add(args[0]);
      }
    });

    connection!.on('NextPlayerTurn', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final data = args[0] as Map<String, dynamic>;
        final nextTurnData = NextPlayerTurnData(
          playerId: data['playerId'] ?? '',
          playerName: data['playerName'] ?? '',
          timeLimit: data['timeLimit'] ?? 15,
        );
        _nextPlayerTurnController.add(nextTurnData);
      }
    });

    connection!.on('TurnReorganized', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        _turnReorganizedController.add(args[0]);
      }
    });

    connection!.on('QuestionRepeated', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final data = args[0] as Map<String, dynamic>;
        final question = Question(
          id: data['questionId'] ?? 0,
          questionText: data['question'] ?? '',
          answers: (data['answers'] as List?)?.map((a) => Answer.fromJson(a as Map<String, dynamic>)).toList() ?? [],
          currentPlayerId: data['currentPlayerId'] ?? '',
        );
        final repeatData = QuestionRepeatedData(
          question: question,
          playerName: data['playerName'] ?? '',
          repeatCount: data['repeatCount'] ?? 0,
        );
        _questionRepeatedController.add(repeatData);
      }
    });

    // Timer Events
    connection!.on('TimerStarted', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final data = args[0] as Map<String, dynamic>;
        final timerData = TimerStartedData(
          type: data['type'] ?? '',
          playerId: data['playerId'] ?? '',
          duration: data['duration'] ?? 0,
          startTime: DateTime.parse(data['startTime'] ?? DateTime.now().toIso8601String()),
        );
        _timerStartedController.add(timerData);
      }
    });

    connection!.on('TimerUpdate', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final data = args[0] as Map<String, dynamic>;
        final updateData = TimerUpdateData(
          type: data['type'] ?? '',
          playerId: data['playerId'] ?? '',
          remainingSeconds: data['remainingSeconds'] ?? 0,
        );
        _timerUpdateController.add(updateData);
      }
    });

    connection!.on('TimerCancelled', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final data = args[0] as Map<String, dynamic>;
        final cancelData = TimerCancelledData(
          type: data['type'] ?? '',
          playerId: data['playerId'] ?? '',
        );
        _timerCancelledController.add(cancelData);
      }
    });

    connection!.on('AllTimersCancelled', (List<Object?>? args) {
      _allTimersCancelledController.add(null);
    });

    connection!.on('PlayerTimedOut', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final data = args[0] as Map<String, dynamic>;
        final timeoutData = PlayerTimedOutData(
          playerId: data['playerId'] ?? '',
          type: data['type'] ?? '',
          message: data['message'] ?? '',
        );
        _playerTimedOutController.add(timeoutData);
      }
    });

    connection!.on('PhaseChanged', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final data = args[0] as Map<String, dynamic>;
        final phaseData = PhaseChangedData(
          oldPhase: data['oldPhase'] ?? '',
          newPhase: data['newPhase'] ?? '',
        );
        _phaseChangedController.add(phaseData);
      }
    });

    connection!.on('CategoryQuestionsLoaded', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        final questions = (args[0] as List).map((q) => Question.fromJson(q as Map<String, dynamic>)).toList();
        _categoryQuestionsLoadedController.add(questions);
      }
    });

    connection!.on('GameEnded', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        _gameEndedController.add(args[0]);
      }
    });

    // Error and Game Left Events
    connection!.on('Error', (List<Object?>? args) {
      if (args != null && args.isNotEmpty) {
        _errorController.add(args[0] as String);
      }
    });

    connection!.on('GameLeft', (List<Object?>? args) {
      print('GameHubService: GameLeft event received from server');
      currentPlayer = null;
      currentGameRoom = null;
      print('GameHubService: Game state cleared, invoking GameLeft event');
      _gameLeftController.add(null);
    });
  }

  // Hub Method Invocations

  /// Create a new game
  Future<void> createGame(String creatorName, {String gameName = '', int maxPlayers = 4, bool isPublic = true}) async {
    if (connection != null) {
      await connection!.send('CreateGame', args: [creatorName, gameName, maxPlayers, isPublic]);
    }
  }

  /// Create a new game with predefined categories
  Future<void> createGameWithCategories(String creatorName, List<int> categoryIds, {String gameName = '', int maxPlayers = 4, bool isPublic = true}) async {
    if (connection != null) {
      await connection!.send('CreateGameWithCategories', args: [creatorName, categoryIds, gameName, maxPlayers, isPublic]);
    }
  }

  /// Join an existing game
  Future<void> joinGame(String gameCode, String playerName) async {
    if (connection != null) {
      await connection!.send('JoinGame', args: [gameCode, playerName]);
    }
  }

  /// Select categories for a game
  Future<void> selectCategories(String gameCode, List<int> categoryIds) async {
    if (connection != null) {
      await connection!.send('SelectCategories', args: [gameCode, categoryIds]);
    }
  }

  /// Start the game
  Future<void> startGame(String gameCode) async {
    if (connection != null) {
      await connection!.send('StartGame', args: [gameCode]);
    }
  }

  /// Select a question
  Future<void> selectQuestion(String gameCode, int questionId) async {
    if (connection != null) {
      await connection!.send('SelectQuestion', args: [gameCode, questionId]);
    }
  }

  /// Submit an answer
  Future<void> submitAnswer(String gameCode, int answerIndex) async {
    if (connection != null) {
      await connection!.send('SubmitAnswer', args: [gameCode, answerIndex]);
    }
  }

  /// Leave the game
  Future<void> leaveGame(String gameCode) async {
    if (connection != null) {
      await connection!.send('LeaveGame', args: [gameCode]);
    }
  }

  /// Load questions for a category
  Future<void> loadCategoryQuestions(String gameCode, int categoryId) async {
    if (connection != null) {
      await connection!.send('LoadCategoryQuestions', args: [gameCode, categoryId]);
    }
  }

  // State Management

  /// Save current game state to SharedPreferences
  Future<void> _saveGameStateToStorage() async {
    try {
      if (currentPlayer != null && currentGameRoom != null) {
        final prefs = await SharedPreferences.getInstance();
        final gameState = {
          'player': currentPlayer!.toJson(),
          'gameRoom': currentGameRoom!.toJson(),
          'timestamp': DateTime.now().toIso8601String(),
        };
        await prefs.setString('rockRivalsGameState', jsonEncode(gameState));
        print('Game state saved to SharedPreferences');
      }
    } catch (error) {
      print('Failed to save game state: $error');
    }
  }

  /// Load game state from SharedPreferences
  Future<bool> _loadGameStateFromStorage() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      final json = prefs.getString('rockRivalsGameState');
      if (json != null) {
        final gameState = jsonDecode(json) as Map<String, dynamic>;
        
        // Check if the saved state is recent (within last 30 minutes)
        final timestamp = DateTime.parse(gameState['timestamp']);
        final now = DateTime.now();
        if (now.difference(timestamp).inMinutes > 30) {
          print('Saved game state is too old, ignoring');
          await _clearGameStateFromStorage();
          return false;
        }

        currentPlayer = Player.fromJson(gameState['player']);
        currentGameRoom = GameRoom.fromJson(gameState['gameRoom']);
        print('Game state loaded: Player=${currentPlayer?.name}, GameCode=${currentGameRoom?.code}');
        return currentPlayer != null && currentGameRoom != null;
      }
    } catch (error) {
      print('Failed to load game state: $error');
    }
    return false;
  }

  /// Clear game state from SharedPreferences
  Future<void> _clearGameStateFromStorage() async {
    try {
      final prefs = await SharedPreferences.getInstance();
      await prefs.remove('rockRivalsGameState');
      print('Game state cleared from SharedPreferences');
    } catch (error) {
      print('Failed to clear game state: $error');
    }
  }

  /// Handle reconnection logic
  Future<void> _handleReconnection() async {
    try {
      print('Handling reconnection...');
      
      final hasGameState = await _loadGameStateFromStorage();
      
      if (hasGameState && currentPlayer != null && currentGameRoom != null) {
        print('Attempting to rejoin game ${currentGameRoom!.code} as ${currentPlayer!.name}');
        
        await joinGame(currentGameRoom!.code, currentPlayer!.name);
        
        // Clear the stored state after successful rejoin attempt
        Timer(const Duration(seconds: 2), () async {
          await _clearGameStateFromStorage();
        });
      } else {
        print('No valid game state found for reconnection');
      }
    } catch (error) {
      print('Error during reconnection: $error');
    }
  }

  /// Check and reconnect manually
  Future<void> checkAndReconnect() async {
    try {
      if (isConnected) {
        final hasGameState = await _loadGameStateFromStorage();
        if (hasGameState) {
          await _handleReconnection();
        }
      }
    } catch (error) {
      print('Error during manual reconnection check: $error');
    }
  }

  // Utility Methods

  /// Check if connected
  bool get isConnected => connection?.state == HubConnectionState.connected;

  /// Get current player
  Player? get currentPlayer => currentPlayer;

  /// Get current game room
  GameRoom? get currentGameRoom => currentGameRoom;

  /// Set authentication token
  void setAuthToken(String token) {
    authToken = token;
  }

  /// Dispose of the connection and all streams
  Future<void> dispose() async {
    if (connection != null) {
      await connection!.stop();
      connection = null;
    }
    
    // Close all stream controllers
    await _connectionStateController.close();
    await _gameCreatedController.close();
    await _playerJoinedController.close();
    await _playerLeftController.close();
    await _playerDisconnectedController.close();
    await _gameRoomUpdatedController.close();
    await _categoriesSelectedController.close();
    await _gameStartedController.close();
    await _turnStartedController.close();
    await _questionSelectedController.close();
    await _playerAnsweredController.close();
    await _correctAnswerRevealedController.close();
    await _questionEndedController.close();
    await _errorController.close();
    await _gameJoinedController.close();
    await _nextPlayerTurnController.close();
    await _turnReorganizedController.close();
    await _gameLeftController.close();
    await _questionRepeatedController.close();
    await _timerStartedController.close();
    await _timerUpdateController.close();
    await _timerCancelledController.close();
    await _allTimersCancelledController.close();
    await _playerTimedOutController.close();
    await _phaseChangedController.close();
    await _categoryQuestionsLoadedController.close();
    await _gameEndedController.close();
  }
}

// Data Models

class Player {
  final String id;
  final String name;
  final int score;
  final String status;
  final String gameRoomId;
  final int joinOrder;
  final DateTime lastActivity;

  Player({
    required this.id,
    required this.name,
    this.score = 0,
    this.status = 'Active',
    this.gameRoomId = '',
    this.joinOrder = 0,
    DateTime? lastActivity,
  }) : lastActivity = lastActivity ?? DateTime.now();

  factory Player.fromJson(Map<String, dynamic> json) {
    return Player(
      id: json['id'] ?? '',
      name: json['name'] ?? '',
      score: json['score'] ?? 0,
      status: json['status'] ?? 'Active',
      gameRoomId: json['gameRoomId'] ?? '',
      joinOrder: json['joinOrder'] ?? 0,
      lastActivity: json['lastActivity'] != null ? DateTime.parse(json['lastActivity']) : DateTime.now(),
    );
  }

  Map<String, dynamic> toJson() {
    return {
      'id': id,
      'name': name,
      'score': score,
      'status': status,
      'gameRoomId': gameRoomId,
      'joinOrder': joinOrder,
      'lastActivity': lastActivity.toIso8601String(),
    };
  }
}

class GameRoom {
  final String code;
  final String name;
  final String creatorName;
  final int maxPlayers;
  final bool isPublic;
  final String status;
  final List<Player> players;
  final List<Category> selectedCategories;
  final GameState gameState;

  GameRoom({
    required this.code,
    required this.name,
    required this.creatorName,
    required this.maxPlayers,
    required this.isPublic,
    required this.status,
    required this.players,
    required this.selectedCategories,
    required this.gameState,
  });

  factory GameRoom.fromJson(Map<String, dynamic> json) {
    return GameRoom(
      code: json['code'] ?? '',
      name: json['name'] ?? '',
      creatorName: json['creatorName'] ?? '',
      maxPlayers: json['maxPlayers'] ?? 4,
      isPublic: json['isPublic'] ?? true,
      status: json['status'] ?? 'Waiting',
      players: (json['players'] as List?)?.map((p) => Player.fromJson(p as Map<String, dynamic>)).toList() ?? [],
      selectedCategories: (json['selectedCategories'] as List?)?.map((c) => Category.fromJson(c as Map<String, dynamic>)).toList() ?? [],
      gameState: GameState.fromJson(json['gameState'] ?? {}),
    );
  }

  Map<String, dynamic> toJson() {
    return {
      'code': code,
      'name': name,
      'creatorName': creatorName,
      'maxPlayers': maxPlayers,
      'isPublic': isPublic,
      'status': status,
      'players': players.map((p) => p.toJson()).toList(),
      'selectedCategories': selectedCategories.map((c) => c.toJson()).toList(),
      'gameState': gameState.toJson(),
    };
  }
}

class Category {
  final int id;
  final String name;
  final String description;
  final String imageFileName;
  final String imageUrl;
  final int questionCount;

  Category({
    required this.id,
    required this.name,
    required this.description,
    required this.imageFileName,
    required this.imageUrl,
    required this.questionCount,
  });

  factory Category.fromJson(Map<String, dynamic> json) {
    return Category(
      id: json['id'] ?? 0,
      name: json['name'] ?? '',
      description: json['description'] ?? '',
      imageFileName: json['imageFileName'] ?? '',
      imageUrl: json['imageUrl'] ?? '',
      questionCount: json['questionCount'] ?? 0,
    );
  }

  Map<String, dynamic> toJson() {
    return {
      'id': id,
      'name': name,
      'description': description,
      'imageFileName': imageFileName,
      'imageUrl': imageUrl,
      'questionCount': questionCount,
    };
  }
}

class GameState {
  final String currentPlayerId;
  final String currentPhase;
  final int? currentQuestionId;
  final List<String> playersAnswered;
  final Map<String, int> playerAnswers;

  GameState({
    required this.currentPlayerId,
    required this.currentPhase,
    this.currentQuestionId,
    required this.playersAnswered,
    required this.playerAnswers,
  });

  factory GameState.fromJson(Map<String, dynamic> json) {
    return GameState(
      currentPlayerId: json['currentPlayerId'] ?? '',
      currentPhase: json['currentPhase'] ?? '',
      currentQuestionId: json['currentQuestionId'],
      playersAnswered: List<String>.from(json['playersAnswered'] ?? []),
      playerAnswers: Map<String, int>.from(json['playerAnswers'] ?? {}),
    );
  }

  Map<String, dynamic> toJson() {
    return {
      'currentPlayerId': currentPlayerId,
      'currentPhase': currentPhase,
      'currentQuestionId': currentQuestionId,
      'playersAnswered': playersAnswered,
      'playerAnswers': playerAnswers,
    };
  }
}

class Question {
  final int id;
  final String questionText;
  final List<Answer> answers;
  final String currentPlayerId;
  final int points;

  Question({
    required this.id,
    required this.questionText,
    required this.answers,
    required this.currentPlayerId,
    this.points = 0,
  });

  factory Question.fromJson(Map<String, dynamic> json) {
    return Question(
      id: json['id'] ?? 0,
      questionText: json['questionText'] ?? json['question'] ?? '',
      answers: (json['answers'] as List?)?.map((a) => Answer.fromJson(a as Map<String, dynamic>)).toList() ?? [],
      currentPlayerId: json['currentPlayerId'] ?? '',
      points: json['points'] ?? 0,
    );
  }

  Map<String, dynamic> toJson() {
    return {
      'id': id,
      'questionText': questionText,
      'answers': answers.map((a) => a.toJson()).toList(),
      'currentPlayerId': currentPlayerId,
      'points': points,
    };
  }
}

class Answer {
  final int id;
  final String text;

  Answer({
    required this.id,
    required this.text,
  });

  factory Answer.fromJson(Map<String, dynamic> json) {
    return Answer(
      id: json['id'] ?? 0,
      text: json['text'] ?? '',
    );
  }

  Map<String, dynamic> toJson() {
    return {
      'id': id,
      'text': text,
    };
  }
}

// Event Data Classes

class TurnStartedData {
  final String currentPlayerId;
  final int timeLimit;
  final bool playerContinues;
  final String continuingPlayerName;

  TurnStartedData({
    required this.currentPlayerId,
    required this.timeLimit,
    required this.playerContinues,
    required this.continuingPlayerName,
  });
}

class PlayerAnsweredData {
  final String playerId;
  final String playerName;
  final bool isCorrect;
  final String message;

  PlayerAnsweredData({
    required this.playerId,
    required this.playerName,
    required this.isCorrect,
    required this.message,
  });
}

class NextPlayerTurnData {
  final String playerId;
  final String playerName;
  final int timeLimit;

  NextPlayerTurnData({
    required this.playerId,
    required this.playerName,
    required this.timeLimit,
  });
}

class QuestionRepeatedData {
  final Question question;
  final String playerName;
  final int repeatCount;

  QuestionRepeatedData({
    required this.question,
    required this.playerName,
    required this.repeatCount,
  });
}

class TimerStartedData {
  final String type;
  final String playerId;
  final int duration;
  final DateTime startTime;

  TimerStartedData({
    required this.type,
    required this.playerId,
    required this.duration,
    required this.startTime,
  });
}

class TimerUpdateData {
  final String type;
  final String playerId;
  final int remainingSeconds;

  TimerUpdateData({
    required this.type,
    required this.playerId,
    required this.remainingSeconds,
  });
}

class TimerCancelledData {
  final String type;
  final String playerId;

  TimerCancelledData({
    required this.type,
    required this.playerId,
  });
}

class PlayerTimedOutData {
  final String playerId;
  final String type;
  final String message;

  PlayerTimedOutData({
    required this.playerId,
    required this.type,
    required this.message,
  });
}

class PhaseChangedData {
  final String oldPhase;
  final String newPhase;

  PhaseChangedData({
    required this.oldPhase,
    required this.newPhase,
  });
}

// Usage Example:
/*
// Initialize the service
final gameHub = GameHubService(baseUrl: 'https://www.rockrivals.app', authToken: 'your-jwt-token');

// Set up event listeners
gameHub.gameCreated.listen((gameRoom) {
  print('Game created: $gameRoom');
});

gameHub.playerJoined.listen((player) {
  print('Player joined: $player');
});

gameHub.error.listen((message) {
  print('Hub error: $message');
});

// Start the connection
await gameHub.start();

// Create a game
await gameHub.createGameWithCategories('PlayerName', [1, 2, 3], gameName: 'My Game', maxPlayers: 4, isPublic: true);

// Join a game
await gameHub.joinGame('ABC123', 'PlayerName');

// Start the game
await gameHub.startGame('ABC123');

// Clean up when done
await gameHub.dispose();
*/
