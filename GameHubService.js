/**
 * Rock Rivals GameHub Service - JavaScript Version
 * Provides real-time communication with the Rock Rivals SignalR Hub
 */

class GameHubService {
    constructor(baseUrl = 'https://www.rockrivals.app', authToken = null) {
        this.baseUrl = baseUrl;
        this.hubUrl = `${baseUrl}/gamehub`;
        this.authToken = authToken;
        this.connection = null;
        this.isReconnecting = false;
        this.reconnectAttempts = 0;
        this.maxReconnectAttempts = 5;
        
        // Current state
        this.currentPlayer = null;
        this.currentGameRoom = null;
        
        // Event handlers
        this.eventHandlers = {
            connectionStateChanged: [],
            gameCreated: [],
            playerJoined: [],
            playerLeft: [],
            playerDisconnected: [],
            gameRoomUpdated: [],
            categoriesSelected: [],
            gameStarted: [],
            turnStarted: [],
            questionSelected: [],
            playerAnswered: [],
            correctAnswerRevealed: [],
            questionEnded: [],
            error: [],
            gameJoined: [],
            nextPlayerTurn: [],
            turnReorganized: [],
            gameLeft: [],
            questionRepeated: [],
            timerStarted: [],
            timerUpdate: [],
            timerCancelled: [],
            allTimersCancelled: [],
            playerTimedOut: [],
            phaseChanged: [],
            categoryQuestionsLoaded: [],
            gameEnded: []
        };
    }

    /**
     * Initialize the SignalR connection
     */
    async start() {
        try {
            // Import SignalR dynamically
            const { HubConnectionBuilder, LogLevel } = await import('@microsoft/signalr');
            
            const connectionBuilder = new HubConnectionBuilder()
                .withUrl(this.hubUrl, {
                    accessTokenFactory: () => this.authToken
                })
                .withAutomaticReconnect([0, 2000, 5000, 10000, 30000])
                .configureLogging(LogLevel.Information);

            this.connection = connectionBuilder.build();

            // Set up connection event handlers
            this.setupConnectionHandlers();
            
            // Set up hub method handlers
            this.setupHubHandlers();

            // Start the connection
            await this.connection.start();
            console.log(`Successfully connected to SignalR hub at ${this.hubUrl}`);
            
        } catch (error) {
            console.error(`Failed to connect to SignalR hub: ${error.message}`);
            this.emit('error', `Connection failed: ${error.message}`);
            throw error;
        }
    }

    /**
     * Set up connection state handlers
     */
    setupConnectionHandlers() {
        this.connection.onclose = async (error) => {
            console.log(`Connection closed: ${error?.message || 'No error'}`);
            this.isReconnecting = false;
            this.emit('connectionStateChanged', false);
            
            // Save game state to localStorage if we have current state
            if (this.currentPlayer && this.currentGameRoom) {
                await this.saveGameStateToStorage();
            }
        };

        this.connection.onreconnecting = (error) => {
            console.log(`Connection reconnecting: ${error?.message || 'No error'}`);
            this.isReconnecting = true;
            this.reconnectAttempts++;
            this.emit('connectionStateChanged', false);
        };

        this.connection.onreconnected = async (connectionId) => {
            console.log(`Connection reconnected: ${connectionId}`);
            this.isReconnecting = false;
            this.reconnectAttempts = 0;
            this.emit('connectionStateChanged', true);
            
            // Try to restore game state and rejoin
            await this.handleReconnection();
        };
    }

    /**
     * Set up hub method event handlers
     */
    setupHubHandlers() {
        // Game Creation Events
        this.connection.on('GameCreated', (data) => {
            console.log('GameCreated:', data);
            try {
                this.currentPlayer = data.player;
                this.currentGameRoom = data.gameRoom;
                this.emit('gameCreated', data.gameRoom);
            } catch (error) {
                console.error('Error processing GameCreated data:', error);
                this.emit('error', `Failed to process game creation: ${error.message}`);
            }
        });

        // Player Events
        this.connection.on('PlayerJoined', (player) => {
            console.log('PlayerJoined event received:', player);
            if (this.currentGameRoom) {
                this.currentGameRoom.players = this.currentGameRoom.players || [];
                this.currentGameRoom.players.push(player);
                console.log(`Added player to CurrentGameRoom. Total players: ${this.currentGameRoom.players.length}`);
            }
            this.emit('playerJoined', player);
        });

        this.connection.on('GameJoined', (data) => {
            console.log('GameJoined:', data);
            this.currentPlayer = data.player;
            this.currentGameRoom = data.gameRoom;
            this.emit('gameJoined', data.player);
        });

        this.connection.on('PlayerLeft', (playerId) => {
            if (this.currentGameRoom && this.currentGameRoom.players) {
                this.currentGameRoom.players = this.currentGameRoom.players.filter(p => p.id !== playerId);
            }
            this.emit('playerLeft', playerId);
        });

        this.connection.on('PlayerDisconnected', (playerId) => {
            if (this.currentGameRoom && this.currentGameRoom.players) {
                const player = this.currentGameRoom.players.find(p => p.id === playerId);
                if (player) {
                    this.currentGameRoom.players = this.currentGameRoom.players.filter(p => p.id !== playerId);
                    console.log(`Player ${player.name} disconnected and removed from CurrentGameRoom. Total players: ${this.currentGameRoom.players.length}`);
                }
            }
            this.emit('playerDisconnected', playerId);
        });

        // Game State Events
        this.connection.on('GameRoomUpdated', (gameRoom) => {
            console.log('GameRoomUpdated:', gameRoom);
            this.currentGameRoom = gameRoom;
            this.emit('gameRoomUpdated', gameRoom);
        });

        this.connection.on('CategoriesSelected', (categories) => {
            this.emit('categoriesSelected', categories);
        });

        this.connection.on('GameStarted', (data) => {
            this.currentGameRoom = data.gameRoom;
            this.emit('gameStarted', data.gameRoom);
        });

        this.connection.on('TurnStarted', (data) => {
            const { currentPlayerId, timeLimit, playerContinues = false, continuingPlayerName = '' } = data;
            this.emit('turnStarted', currentPlayerId, timeLimit, playerContinues, continuingPlayerName);
        });

        this.connection.on('QuestionSelected', (data) => {
            const question = {
                id: data.id,
                questionText: data.question,
                answers: data.answers,
                currentPlayerId: data.currentPlayerId
            };
            this.emit('questionSelected', question);
        });

        this.connection.on('PlayerAnswered', (data) => {
            const { playerId, playerName, isCorrect, message } = data;
            this.emit('playerAnswered', playerId, playerName, isCorrect, message);
        });

        this.connection.on('CorrectAnswerRevealed', (data) => {
            this.emit('correctAnswerRevealed', data);
        });

        this.connection.on('QuestionEnded', (results) => {
            this.emit('questionEnded', results);
        });

        this.connection.on('NextPlayerTurn', (data) => {
            const { playerId, playerName, timeLimit } = data;
            this.emit('nextPlayerTurn', playerId, playerName, timeLimit);
        });

        this.connection.on('TurnReorganized', (data) => {
            this.emit('turnReorganized', data);
        });

        this.connection.on('QuestionRepeated', (data) => {
            const question = {
                id: data.questionId,
                questionText: data.question,
                answers: data.answers,
                currentPlayerId: data.currentPlayerId
            };
            this.emit('questionRepeated', question, data.playerName, data.repeatCount);
        });

        // Timer Events
        this.connection.on('TimerStarted', (data) => {
            const { type, playerId, duration, startTime } = data;
            this.emit('timerStarted', type, playerId, duration, new Date(startTime));
        });

        this.connection.on('TimerUpdate', (data) => {
            const { type, playerId, remainingSeconds } = data;
            this.emit('timerUpdate', type, playerId, remainingSeconds);
        });

        this.connection.on('TimerCancelled', (data) => {
            const { type, playerId } = data;
            this.emit('timerCancelled', type, playerId);
        });

        this.connection.on('AllTimersCancelled', () => {
            this.emit('allTimersCancelled');
        });

        this.connection.on('PlayerTimedOut', (data) => {
            const { playerId, type, message } = data;
            this.emit('playerTimedOut', playerId, type, message);
        });

        this.connection.on('PhaseChanged', (data) => {
            const { oldPhase, newPhase } = data;
            this.emit('phaseChanged', oldPhase, newPhase);
        });

        this.connection.on('CategoryQuestionsLoaded', (questions) => {
            this.emit('categoryQuestionsLoaded', questions);
        });

        this.connection.on('GameEnded', (data) => {
            this.emit('gameEnded', data);
        });

        // Error and Game Left Events
        this.connection.on('Error', (message) => {
            this.emit('error', message);
        });

        this.connection.on('GameLeft', () => {
            console.log('GameHubService: GameLeft event received from server');
            this.currentPlayer = null;
            this.currentGameRoom = null;
            console.log('GameHubService: Game state cleared, invoking GameLeft event');
            this.emit('gameLeft');
        });
    }

    // Hub Method Invocations

    /**
     * Create a new game
     */
    async createGame(creatorName, gameName = '', maxPlayers = 4, isPublic = true) {
        if (this.connection) {
            await this.connection.send('CreateGame', creatorName, gameName, maxPlayers, isPublic);
        }
    }

    /**
     * Create a new game with predefined categories
     */
    async createGameWithCategories(creatorName, categoryIds, gameName = '', maxPlayers = 4, isPublic = true) {
        if (this.connection) {
            await this.connection.send('CreateGameWithCategories', creatorName, categoryIds, gameName, maxPlayers, isPublic);
        }
    }

    /**
     * Join an existing game
     */
    async joinGame(gameCode, playerName) {
        if (this.connection) {
            await this.connection.send('JoinGame', gameCode, playerName);
        }
    }

    /**
     * Select categories for a game
     */
    async selectCategories(gameCode, categoryIds) {
        if (this.connection) {
            await this.connection.send('SelectCategories', gameCode, categoryIds);
        }
    }

    /**
     * Start the game
     */
    async startGame(gameCode) {
        if (this.connection) {
            await this.connection.send('StartGame', gameCode);
        }
    }

    /**
     * Select a question
     */
    async selectQuestion(gameCode, questionId) {
        if (this.connection) {
            await this.connection.send('SelectQuestion', gameCode, questionId);
        }
    }

    /**
     * Submit an answer
     */
    async submitAnswer(gameCode, answerIndex) {
        if (this.connection) {
            await this.connection.send('SubmitAnswer', gameCode, answerIndex);
        }
    }

    /**
     * Leave the game
     */
    async leaveGame(gameCode) {
        if (this.connection) {
            await this.connection.send('LeaveGame', gameCode);
        }
    }

    /**
     * Load questions for a category
     */
    async loadCategoryQuestions(gameCode, categoryId) {
        if (this.connection) {
            await this.connection.send('LoadCategoryQuestions', gameCode, categoryId);
        }
    }

    // Event Management

    /**
     * Add an event listener
     */
    on(eventName, handler) {
        if (this.eventHandlers[eventName]) {
            this.eventHandlers[eventName].push(handler);
        }
    }

    /**
     * Remove an event listener
     */
    off(eventName, handler) {
        if (this.eventHandlers[eventName]) {
            const index = this.eventHandlers[eventName].indexOf(handler);
            if (index > -1) {
                this.eventHandlers[eventName].splice(index, 1);
            }
        }
    }

    /**
     * Emit an event to all listeners
     */
    emit(eventName, ...args) {
        if (this.eventHandlers[eventName]) {
            this.eventHandlers[eventName].forEach(handler => {
                try {
                    handler(...args);
                } catch (error) {
                    console.error(`Error in event handler for ${eventName}:`, error);
                }
            });
        }
    }

    // State Management

    /**
     * Save current game state to localStorage
     */
    async saveGameStateToStorage() {
        try {
            if (this.currentPlayer && this.currentGameRoom) {
                const gameState = {
                    player: this.currentPlayer,
                    gameRoom: this.currentGameRoom,
                    timestamp: new Date().toISOString()
                };
                localStorage.setItem('rockRivalsGameState', JSON.stringify(gameState));
                console.log('Game state saved to local storage');
            }
        } catch (error) {
            console.error('Failed to save game state:', error);
        }
    }

    /**
     * Load game state from localStorage
     */
    async loadGameStateFromStorage() {
        try {
            const json = localStorage.getItem('rockRivalsGameState');
            if (json) {
                const gameState = JSON.parse(json);
                
                // Check if the saved state is recent (within last 30 minutes)
                const timestamp = new Date(gameState.timestamp);
                const now = new Date();
                if (now - timestamp > 30 * 60 * 1000) { // 30 minutes
                    console.log('Saved game state is too old, ignoring');
                    await this.clearGameStateFromStorage();
                    return false;
                }

                this.currentPlayer = gameState.player;
                this.currentGameRoom = gameState.gameRoom;
                console.log(`Game state loaded: Player=${this.currentPlayer?.name}, GameCode=${this.currentGameRoom?.code}`);
                return this.currentPlayer && this.currentGameRoom;
            }
        } catch (error) {
            console.error('Failed to load game state:', error);
        }
        return false;
    }

    /**
     * Clear game state from localStorage
     */
    async clearGameStateFromStorage() {
        try {
            localStorage.removeItem('rockRivalsGameState');
            console.log('Game state cleared from local storage');
        } catch (error) {
            console.error('Failed to clear game state:', error);
        }
    }

    /**
     * Handle reconnection logic
     */
    async handleReconnection() {
        try {
            console.log('Handling reconnection...');
            
            const hasGameState = await this.loadGameStateFromStorage();
            
            if (hasGameState && this.currentPlayer && this.currentGameRoom) {
                console.log(`Attempting to rejoin game ${this.currentGameRoom.code} as ${this.currentPlayer.name}`);
                
                await this.joinGame(this.currentGameRoom.code, this.currentPlayer.name);
                
                // Clear the stored state after successful rejoin attempt
                setTimeout(async () => {
                    await this.clearGameStateFromStorage();
                }, 2000);
            } else {
                console.log('No valid game state found for reconnection');
            }
        } catch (error) {
            console.error('Error during reconnection:', error);
        }
    }

    /**
     * Check and reconnect manually
     */
    async checkAndReconnect() {
        try {
            if (this.isConnected) {
                const hasGameState = await this.loadGameStateFromStorage();
                if (hasGameState) {
                    await this.handleReconnection();
                }
            }
        } catch (error) {
            console.error('Error during manual reconnection check:', error);
        }
    }

    // Utility Methods

    /**
     * Check if connected
     */
    get isConnected() {
        return this.connection && this.connection.state === 'Connected';
    }

    /**
     * Get current player
     */
    get currentPlayer() {
        return this.currentPlayer;
    }

    /**
     * Get current game room
     */
    get currentGameRoom() {
        return this.currentGameRoom;
    }

    /**
     * Set authentication token
     */
    setAuthToken(token) {
        this.authToken = token;
    }

    /**
     * Dispose of the connection
     */
    async dispose() {
        if (this.connection) {
            await this.connection.stop();
            this.connection = null;
        }
    }
}

// Export for different module systems
if (typeof module !== 'undefined' && module.exports) {
    module.exports = GameHubService;
} else if (typeof define === 'function' && define.amd) {
    define([], () => GameHubService);
} else {
    window.GameHubService = GameHubService;
}

// Usage Example:
/*
// Initialize the service
const gameHub = new GameHubService('https://www.rockrivals.app', 'your-jwt-token');

// Set up event listeners
gameHub.on('gameCreated', (gameRoom) => {
    console.log('Game created:', gameRoom);
});

gameHub.on('playerJoined', (player) => {
    console.log('Player joined:', player);
});

gameHub.on('error', (message) => {
    console.error('Hub error:', message);
});

// Start the connection
await gameHub.start();

// Create a game
await gameHub.createGameWithCategories('PlayerName', [1, 2, 3], 'My Game', 4, true);

// Join a game
await gameHub.joinGame('ABC123', 'PlayerName');

// Start the game
await gameHub.startGame('ABC123');

// Clean up when done
await gameHub.dispose();
*/
