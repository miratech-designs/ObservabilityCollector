/**
 * Observability Collector Dashboard
 * Vanilla ES Module implementation - no build step required
 */

const API_BASE = '/api';
const REFRESH_INTERVAL = 3000; // 3 seconds
const MAX_LOGS_DISPLAY = 100;

// Application state
let currentState = {
    apps: [],
    currentApp: null,
    lastUpdate: Date.now(),
    connectionStatus: 'disconnected'
};

// DOM Elements
const elements = {
    appList: document.getElementById('app-list'),
    appListSection: document.getElementById('app-list-section'),
    appDetailSection: document.getElementById('app-detail-section'),
    backToListBtn: document.getElementById('back-to-list'),
    appDetailName: document.getElementById('app-detail-name'),
    connectionStatus: document.getElementById('connection-status'),
    lastUpdate: document.getElementById('last-update'),
    processList: document.getElementById('process-list'),

    // Metrics
    metricLastHeartbeat: document.getElementById('metric-last-hearbeat'),
    metricProcessCount: document.getElementById('metric-process-count'),
    metricRunning: document.getElementById('metric-process-running'),
    metricErrorCount: document.getElementById('metric-error-count')
};

/**
 * Format duration in a human-readable format
 */
function formatDuration(start, end) {
    if (!start) return '--';
    const now = end ? new Date(end) : new Date();
    const diff = Math.floor((now - new Date(start)) / 1000);

    if (diff < 60) return `${diff}s`;
    if (diff < 3600) return `${Math.floor(diff / 60)}m`;
    if (diff < 86400) return `${Math.floor(diff / 3600)}h`;
    return `${Math.floor(diff / 86400)}d`;
}

/**
 * Format timestamp for display
 */
function formatTimestamp(isoString) {
    if (!isoString) return '--';
    const date = new Date(isoString);
    return date.toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' });
}

/**
 * Format last seen time
 */
function formatLastSeen(timestamp) {
    if (!timestamp) return 'Never';
    const date = new Date(timestamp);
    const now = new Date();
    const diffMinutes = Math.floor((now - date) / 60000);

    if (diffMinutes < 1) return 'Just now';
    if (diffMinutes < 60) return `${diffMinutes}m ago`;
    if (diffMinutes < 1440) return `${Math.floor(diffMinutes / 60)}h ago`;
    return `${Math.floor(diffMinutes / 1440)}d ago`;
}

/**
 * Get CSS class for progress status
 */
function getStatusClass(status) {
    const classes = {
        'Running': 'status-badge-running',
        'Completed': 'status-badge-completed',
        'Failed': 'status-badge-failed',
        'Cancelled': 'status-badge-pending',
        'Unknown': 'status-badge-pending'
    };
    return classes[status] || 'status-badge-pending';
}

/**
 * Fetch apps from API
 */
async function fetchApps() {
    try {
        const response = await fetch(`${API_BASE}/apps`);
        if (!response.ok) throw new Error(`HTTP ${response.status}`);

        const apps = await response.json();
        currentState.apps = apps;
        updateAppList();
        updateConnectionStatus('connected');
        return apps;
    } catch (error) {
        console.error('Failed to fetch apps:', error);
        updateConnectionStatus('disconnected');
        return [];
    }
}

/**
 * Fetch a specific app's details
 */
async function fetchApp(appId) {
    try {
        const response = await fetch(`${API_BASE}/apps/${appId}`);
        if (!response.ok) {
            if (response.status === 404) return null;
            throw new Error(`HTTP ${response.status}`);
        }
        return await response.json();
    } catch (error) {
        console.error(`Failed to fetch app ${appId}:`, error);
        return null;
    }
}

/**
 * Fetch recent logs for an app
 */
async function fetchLogs(appId, processId = null, count = 50) {
    try {
        const params = new URLSearchParams({ count: count.toString() });
        if (processId) params.set('processId', processId);

        const response = await fetch(`${API_BASE}/apps/${appId}/logs?${params}`);
        if (!response.ok) throw new Error(`HTTP ${response.status}`);
        return await response.json();
    } catch (error) {
        console.error('Failed to fetch logs:', error);
        return [];
    }
}

/**
 * Fetch metric history for an app
 */
async function fetchMetrics(appId, metricName, window = '5m') {
    try {
        const response = await fetch(`${API_BASE}/apps/${appId}/metrics/${metricName}?window=${window}`);
        if (!response.ok) throw new Error(`HTTP ${response.status}`);
        return await response.json();
    } catch (error) {
        console.error(`Failed to fetch metric ${metricName}:`, error);
        return [];
    }
}

/**
 * Update connection status indicator
 */
function updateConnectionStatus(status) {
    currentState.connectionStatus = status;
    const el = elements.connectionStatus;
    el.textContent = status === 'connected' ? 'Connected' : 'Offline';
    el.className = `status-indicator status-${status}`;
}

/**
 * Update last update timestamp
 */
function updateLastUpdate() {
    currentState.lastUpdate = Date.now();
    elements.lastUpdate.textContent = new Date().toLocaleTimeString([], {
        hour: '2-digit',
        minute: '2-digit',
        second: '2-digit'
    });
}

/**
 * Render the app list
 */
function updateAppList() {
    const container = elements.appList;

    if (!currentState.apps || currentState.apps.length === 0) {
        container.innerHTML = '<div class="loading">No applications found</div>';
        return;
    }

    container.innerHTML = currentState.apps.map(app => {
        const isActive = app.Identity && app.Identity.AppId;
        const isCurrent = currentState.currentApp?.Identity?.AppId === app.Identity?.AppId;

        return `
            <div class="app-card ${isCurrent ? 'active' : ''}" onclick="showAppDetails('${app.Identity.AppId}')">
                <div class="app-card-header">
                    <div class="app-card-title">${app.Identity?.AppName || 'Unknown App'}</div>
                    <div class="app-card-status ${getStatusClass(getMainStatus(app))}">
                        ${getStatusEmoji(getMainStatus(app))}
                    </div>
                </div>
                <div class="app-card-meta">
                    <span>Last: ${formatLastSeen(app.LastHeartbeat)}</span>
                    <span>${app.Processes?.length || 0} processes</span>
                </div>
            </div>
        `;
    }).join('');
}

/**
 * Get main status for an app (most critical process)
 */
function getMainStatus(app) {
    if (!app?.Processes?.length) return 'Unknown';

    const statuses = ['Failed', 'Running', 'Cancelled', 'Completed'];
    for (const status of statuses) {
        if (app.Processes.some(p => p.Status === status)) return status;
    }
    return 'Unknown';
}

function getStatusEmoji(status) {
    const emojis = {
        'Running': '▶',
        'Completed': '✓',
        'Failed': '✗',
        'Cancelled': '⊘',
        'Unknown': '•'
    };
    return emojis[status] || '•';
}

/**
 * Show app details view
 */
async function showAppDetails(appId) {
    const app = await fetchApp(appId);
    if (!app) {
        console.error('App not found:', appId);
        return;
    }

    currentState.currentApp = app;

    // Update detail view
    elements.appDetailName.textContent = app.Identity?.AppName || 'Unknown';
    elements.processList.innerHTML = app.Processes?.map(p => `
        <div class="process-card" onclick="showProcessLogs('${appId}', '${p.ProcessId}')">
            <div class="process-header">
                <span class="process-name">${p.ProcessName}</span>
                <span class="process-status ${getStatusClass(p.Status)}">${p.Status}</span>
            </div>
            <div class="progress-container">
                <div class="progress-bar">
                    <div class="progress-fill" style="width: ${p.PercentComplete}%"></div>
                </div>
                <span class="progress-text">${Math.round(p.PercentComplete)}%</span>
            </div>
            <div class="process-step">${p.CurrentStep}</div>
        </div>
    `).join('') || '<div class="loading">No processes found</div>';

    // Update metrics
    const running = app.Processes?.filter(p => p.Status === 'Running').length || 0;
    const failed = app.Processes?.filter(p => p.Status === 'Failed').length || 0;

    elements.metricLastHeartbeat.textContent = formatLastSeen(app.LastHeartbeat);
    elements.metricProcessCount.textContent = app.Processes?.length || 0;
    elements.metricRunning.textContent = running;
    elements.metricErrorCount.textContent = failed;

    // Switch to detail view
    elements.appListSection.classList.add('hidden');
    elements.appDetailSection.classList.remove('hidden');
}

/**
 * Show logs for a specific process
 */
async function showProcessLogs(appId, processId) {
    const app = currentState.currentApp;
    if (!app) return;

    const logs = await fetchLogs(appId, processId, MAX_LOGS_DISPLAY);

    // This would open a log viewer modal - for now just console log
    console.log('Process logs:', logs);

    // In a full implementation, we'd show a modal with log entries
}

/**
 * Go back to app list
 */
function goBackToList() {
    currentState.currentApp = null;
    elements.appDetailSection.classList.add('hidden');
    elements.appListSection.classList.remove('hidden');
}

/**
 * Refresh all data
 */
async function refreshData() {
    await fetchApps();
    if (currentState.currentApp) {
        await fetchApp(currentState.currentApp.Identity?.AppId);
    }
    updateLastUpdate();
}

/**
 * Initialize the dashboard
 */
async function init() {
    // Set up event listeners
    elements.backToListBtn.addEventListener('click', goBackToList);

    // Initial load
    await refreshData();

    // Set up auto-refresh
    setInterval(refreshData, REFRESH_INTERVAL);

    console.log('Observability Collector Dashboard initialized');
}

// Make functions globally available for inline onclick handlers
window.showAppDetails = showAppDetails;
window.showProcessLogs = showProcessLogs;
window.goBackToList = goBackToList;

// Start the app
document.addEventListener('DOMContentLoaded', init);