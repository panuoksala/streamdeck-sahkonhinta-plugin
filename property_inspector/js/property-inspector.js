// global websocket, used to communicate from/to Stream Deck software
// as well as some info about our plugin, as sent by Stream Deck software 
var websocket = null,
    uuid = null,
    inInfo = null,
    actionInfo = {},
    settingsModel = {};

function connectElgatoStreamDeckSocket(inPort, inUUID, inRegisterEvent, inInfo, inActionInfo) {
    uuid = inUUID;
    actionInfo = JSON.parse(inActionInfo);
    inInfo = JSON.parse(inInfo);
    websocket = new WebSocket('ws://localhost:' + inPort);

    //initialize values
    if (actionInfo.payload.settings.settingsModel) {
        settingsModel.LowPriceThreshold = actionInfo.payload.settings.settingsModel.LowPriceThreshold;
        settingsModel.HighPriceThreshold = actionInfo.payload.settings.settingsModel.HighPriceThreshold;
        settingsModel.LowPriceColor = actionInfo.payload.settings.settingsModel.LowPriceColor;
        settingsModel.MediumPriceColor = actionInfo.payload.settings.settingsModel.MediumPriceColor;
        settingsModel.HighPriceColor = actionInfo.payload.settings.settingsModel.HighPriceColor;
        settingsModel.ErrorMessage = actionInfo.payload.settings.settingsModel.ErrorMessage;
    } else {
        settingsModel.LowPriceThreshold = 5;
        settingsModel.HighPriceThreshold = 15;
        settingsModel.LowPriceColor = "#2ecc71";
        settingsModel.MediumPriceColor = "#f1c40f";
        settingsModel.HighPriceColor = "#e74c3c";
        settingsModel.ErrorMessage = "";
    }

    document.getElementById('txtLowPriceThreshold').value = settingsModel.LowPriceThreshold;
    document.getElementById('txtHighPriceThreshold').value = settingsModel.HighPriceThreshold;
    document.getElementById('txtLowPriceColor').value = settingsModel.LowPriceColor;
    document.getElementById('txtMediumPriceColor').value = settingsModel.MediumPriceColor;
    document.getElementById('txtHighPriceColor').value = settingsModel.HighPriceColor;
    document.getElementById('error_message').innerHTML = settingsModel.ErrorMessage;

    websocket.onopen = function () {
        var json = { event: inRegisterEvent, uuid: inUUID };
        // register property inspector to Stream Deck
        websocket.send(JSON.stringify(json));
    };

    websocket.onmessage = function (evt) {
        // Received message from Stream Deck
        var jsonObj = JSON.parse(evt.data);
        var sdEvent = jsonObj['event'];
        switch (sdEvent) {
            case "didReceiveSettings":
                if (jsonObj.payload.settings.settingsModel.LowPriceThreshold !== undefined) {
                    settingsModel.LowPriceThreshold = jsonObj.payload.settings.settingsModel.LowPriceThreshold;
                    showValue('txtLowPriceThreshold', settingsModel.LowPriceThreshold);
                }
                if (jsonObj.payload.settings.settingsModel.HighPriceThreshold !== undefined) {
                    settingsModel.HighPriceThreshold = jsonObj.payload.settings.settingsModel.HighPriceThreshold;
                    showValue('txtHighPriceThreshold', settingsModel.HighPriceThreshold);
                }
                if (jsonObj.payload.settings.settingsModel.LowPriceColor !== undefined) {
                    settingsModel.LowPriceColor = jsonObj.payload.settings.settingsModel.LowPriceColor;
                    showValue('txtLowPriceColor', settingsModel.LowPriceColor);
                }
                if (jsonObj.payload.settings.settingsModel.MediumPriceColor !== undefined) {
                    settingsModel.MediumPriceColor = jsonObj.payload.settings.settingsModel.MediumPriceColor;
                    showValue('txtMediumPriceColor', settingsModel.MediumPriceColor);
                }
                if (jsonObj.payload.settings.settingsModel.HighPriceColor !== undefined) {
                    settingsModel.HighPriceColor = jsonObj.payload.settings.settingsModel.HighPriceColor;
                    showValue('txtHighPriceColor', settingsModel.HighPriceColor);
                }
                if (jsonObj.payload.settings.settingsModel.ErrorMessage) {
                    settingsModel.ErrorMessage = jsonObj.payload.settings.settingsModel.ErrorMessage;
                    document.getElementById('error_message').innerHTML = settingsModel.ErrorMessage;
                }
                break;
            default:
                break;
        }
    };
}

// The plugin sends the settings back after every change. Writing into the field being edited would
// move the caret and drop a half-typed decimal ("7." reads as empty), so that field is left alone.
const showValue = (id, value) => {
    const field = document.getElementById(id);
    if (field !== document.activeElement) {
        field.value = value;
    }
};

const setSettings = (value, param) => {
    if (websocket) {
        settingsModel[param] = value;
        var json = {
            "event": "setSettings",
            "context": uuid,
            "payload": {
                "settingsModel": settingsModel
            }
        };
        websocket.send(JSON.stringify(json));
    }
};
